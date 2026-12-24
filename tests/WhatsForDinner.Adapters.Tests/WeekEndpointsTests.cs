using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Pdf;
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Adapters.Rewe;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Tests;

public sealed class WeekEndpointsTests : IAsyncLifetime
{
    private static readonly Recipe Curry = Recipe.Create(new HelloFreshSource("curry"), new RecipeContent("Curry")
    {
        Ingredients =
        [
            new("Salz", new Dictionary<int, Amount>()),
            new("Drachenfrucht/Mondkraut", new Dictionary<int, Amount> { [2] = new(1, Unit.Piece) }),
            new("Karotte", new Dictionary<int, Amount> { [2] = new(1.5m, Unit.Piece) }),
        ],
        Steps = [new RecipeStep("Cook", null)],
        Picture = "p.jpg",
    });

    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("week-tests");
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var mongo = new MongoOptions { ConnectionString = "mongodb://127.0.0.1:1" }; // never asked
        builder.Services.AddApplication().AddBasket().AddBooklet().AddStrictJson().AddIngredients().AddMongo(mongo).AddMongoSyncQueue(mongo)
            .AddSingleton<IHouseholdRepository, Households>()
            .AddSingleton<IWeekPlanRepository, Plans>()
            .AddSingleton<IWeekMenuRepository, OneMenu>()
            .AddSingleton<IRecipeRepository, OneRecipe>()
            .AddSingleton<IShoppingTickRepository, Ticks>()
            .AddSingleton<ISentNoteLineRepository, SentLines>()
            .AddSingleton<IRecipeRecordRepository, Records>()
            .AddSingleton<IPantryRepository, PantryItems>()
            .AddRewe()
            .AddBookletPrinter()
            .AddRecipeFiles(new FilesOptions { Path = _files.FullName })
            .AddAppAuth(new AuthOptions(), development: true)
            .AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, RoleFromHeader>("test", null);
        _app = builder.Build();
        _app.UseDomainErrors();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapApi();
        _app.MapBooklets();
        await _app.StartAsync(Ct);
        _http = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
        _http.DefaultRequestHeaders.Add("role", Roles.Premium);
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
        _files.Delete(recursive: true);
    }

    [Fact]
    public async Task The_booklet_of_a_week_is_a_pdf_behind_a_signed_link()
    {
        var booklet = (await _http.GetFromJsonAsync<BookletDto[]>("api/weeks/booklets", Ct))![0];
        using var anonymous = new HttpClient { BaseAddress = _http.BaseAddress };

        var response = await anonymous.GetAsync(booklet.Url, Ct);

        response.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF"u8.ToArray(), (await response.Content.ReadAsByteArrayAsync(Ct))[..4]);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await anonymous.GetAsync(booklet.Url.Replace("signature=", "signature=x"), Ct)).StatusCode);
    }

    [Fact]
    public async Task The_general_mix_applies_to_an_open_week_until_it_gets_its_own()
    {
        (await _http.PutAsJsonAsync("api/household/settings", new HouseholdSettingsDto(3, 2, null, ["Fish"]), Ct))
            .EnsureSuccessStatusCode();
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}";

        var plan = await _http.GetFromJsonAsync<WeekPlanDto>(url, Ct);
        Assert.Equal(["Fish"], plan!.Mix);
        Assert.Equal(["Fish"], plan.UnfilledWishes);
        Assert.False(plan.HasOwnMix);

        var changed = await (await _http.PutAsJsonAsync($"{url}/mix", new WeekMixDto(["Meat"]), Ct))
            .Content.ReadFromJsonAsync<WeekPlanDto>(Ct);
        Assert.Equal(["Meat"], changed!.Mix);
        Assert.True(changed.HasOwnMix);
    }

    [Theory]
    [InlineData("servings", """{"servings":3}""", "DishNotPlanned")]
    [InlineData("skipped", """{"isSkipped":true}""", "DishNotPlanned")]
    public async Task Refuses_to_change_a_dish_that_is_not_planned(string action, string body, string code)
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];

        var response = await _http.PutAsync($"api/weeks/{week.Year}/{week.Week}/dishes/{Guid.NewGuid()}/{action}",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ErrorDto>(Ct))!.Code);
    }

    [Fact]
    public async Task A_recipe_can_be_planned_for_a_week()
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}";
        Assert.False(Assert.Single((await _http.GetFromJsonAsync<WeekPlanDto>(url, Ct))!.Dishes).IsChosen);

        var response = await _http.PutAsJsonAsync($"{url}/dishes/{Curry.Id}", new PlanDishDto(null), Ct);

        Assert.True(Assert.Single((await response.Content.ReadFromJsonAsync<WeekPlanDto>(Ct))!.Dishes).IsChosen);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _http.PutAsJsonAsync($"{url}/dishes/{Guid.NewGuid()}", new PlanDishDto(null), Ct)).StatusCode);
    }

    [Fact]
    public async Task The_shopping_list_has_its_items_and_a_text_and_can_be_ticked()
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}/shopping-list";

        var list = await _http.GetFromJsonAsync<ShoppingListDto>(url, Ct);
        Assert.Equal([("Karotte", "Produce"), ("Drachenfrucht/Mondkraut", null)],
            list!.Items.Select(i => (i.Name, i.Aisle)));
        Assert.Equal(["Salz"], list.Staples.Select(i => i.Name));
        Assert.Equal("Karotte: 2 Stück\nDrachenfrucht/Mondkraut: 1 Stück\n\nHast du wahrscheinlich:\nSalz", list.Text);

        await TickAsync(url, list.Items[1].Key, "Bought");
        var ticked = await TickAsync(url, "salz", "HaveIt");
        Assert.Equal("Bought", ticked.Items[1].Tick);
        Assert.Equal("HaveIt", ticked.Staples[0].Tick);
        Assert.Equal("Karotte: 2 Stück", ticked.Text);

        Assert.Null((await TickAsync(url, list.Items[1].Key, null)).Items[1].Tick);
    }

    [Fact]
    public async Task What_was_handed_to_the_note_is_not_offered_again()
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}/shopping-list";
        var list = await _http.GetFromJsonAsync<ShoppingListDto>(url, Ct);
        Assert.Equal("Karotte: 2 Stück\nDrachenfrucht/Mondkraut: 1 Stück\nSalz", list!.Note!.NewText);
        Assert.Equal(list.Note.NewText, list.Note.AllText);
        Assert.False(list.Note.HasSent);

        var response = await _http.PostAsJsonAsync($"{url}/note-sent", new NoteSentDto(list.Note.Open), Ct);
        response.EnsureSuccessStatusCode();

        var after = await response.Content.ReadFromJsonAsync<ShoppingListDto>(Ct);
        Assert.Equal("", after!.Note!.NewText);
        Assert.True(after.Note.HasSent);
        Assert.Equal(list.Text, after.Text);
    }

    [Fact]
    public async Task The_form_for_the_basket_holds_what_is_still_to_order()
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}/shopping-list";
        var list = await _http.GetFromJsonAsync<ShoppingListDto>(url, Ct);
        Assert.Contains("2 Karotte", list!.Basket!.Value);
        Assert.DoesNotContain("Salz", list.Basket.Value);

        await TickAsync(url, list.Items[0].Key, "HaveIt");
        Assert.Null((await TickAsync(url, list.Items[1].Key, "Bought")).Basket);

        Assert.Equal(HttpStatusCode.NoContent, (await _http.PostAsync($"{url}/basket-sent", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task What_is_in_the_pantry_is_not_on_the_list_and_an_empty_staple_is_to_be_bought()
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];
        var url = $"api/weeks/{week.Year}/{week.Week}/shopping-list";

        var salt = Assert.Single((await PantryAsync("salz", new AmountDto(1, "pack"))).Items);
        Assert.Equal(("Salz", new AmountDto(500, "g"), false, "Enough"), (salt.Name, salt.Rest, salt.IsEstimate, salt.State));
        Assert.Empty((await _http.GetFromJsonAsync<ShoppingListDto>(url, Ct))!.Staples);

        Assert.Equal("Empty", Assert.Single((await PantryAsync("salz/empty")).Items).State);
        var list = await _http.GetFromJsonAsync<ShoppingListDto>(url, Ct);
        Assert.Empty(list!.Staples);
        Assert.True(list.Items.Single(i => i.Key == "salz").IsStockUp);
        Assert.Contains("500 g Salz", list.Basket!.Value);

        await TickAsync(url, "salz", "Bought");
        Assert.Equal("Low", Assert.Single((await PantryAsync("karotte", new AmountDto(1, "piece"))).Items, i => i.Name == "Karotte").State);
        Assert.Equal("Enough", Assert.Single((await PantryAsync("karotte/confirmed")).Items, i => i.Name == "Karotte").State);

        var response = await _http.DeleteAsync("api/pantry/karotte", Ct);
        Assert.Equal(["Salz"], (await response.Content.ReadFromJsonAsync<PantryDto>(Ct))!.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Ingredients_can_be_ticked_off_in_a_recipe()
    {
        var response = await _http.PutAsJsonAsync($"api/recipes/{Curry.Id}/at-home", new TickIngredientDto("Karotte", 2, true), Ct);

        Assert.Equal([false, null, true], (await response.Content.ReadFromJsonAsync<IngredientsAtHomeDto>(Ct))!.IsAtHome);
        var recipe = await _http.GetFromJsonAsync<RecipeDto>($"api/recipes/{Curry.Id}", Ct);
        Assert.Equal([false, null, true], recipe!.Ingredients.Select(i => i.IsAtHome));
        Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync(
            $"api/recipes/{Guid.NewGuid()}/at-home", new TickIngredientDto("Karotte", 2, true), Ct)).StatusCode);
    }

    [Theory]
    [InlineData("mondkraut", 1, "g", "IngredientUnknown")]
    [InlineData("wasser", 1, "l", "NotForPantry")]
    [InlineData("salz", 0, "g", "AmountNotPositive")]
    [InlineData("salz", 1, " ", "UnitMissing")]
    [InlineData("salz", 1, "Bund", "UnitDoesNotFit")]
    [InlineData("salz", 1e20, "piece", "AmountTooLarge")]
    public async Task Refuses_what_cannot_be_in_the_pantry(string id, double value, string unit, string code)
    {
        var response = await _http.PutAsJsonAsync($"api/pantry/{id}", new AmountDto((decimal)value, unit), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ErrorDto>(Ct))!.Code);
    }

    [Theory]
    [InlineData("reis", "Bought", "ItemNotOnList")]
    [InlineData("karotte", "bought", "TickUnknown")]
    public async Task Refuses_a_wrong_tick(string key, string tick, string code)
    {
        var week = (await _http.GetFromJsonAsync<WeekDto[]>("api/weeks", Ct))![0];

        var response = await _http.PutAsJsonAsync($"api/weeks/{week.Year}/{week.Week}/shopping-list/ticks",
            new ShoppingTickDto(key, tick), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ErrorDto>(Ct))!.Code);
    }

    [Theory]
    [InlineData("api/weeks/2020/1")]
    [InlineData("api/weeks/2020/1/shopping-list")]
    public async Task A_past_week_never_planned_is_not_found(string url) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(url, Ct)).StatusCode);

    [Theory]
    [InlineData("api/weeks")]
    [InlineData("api/weeks/2026/52/shopping-list")]
    [InlineData("api/weeks/2026/52")]
    [InlineData("api/pantry")]
    public async Task Needs_the_premium_role(string url)
    {
        _http.DefaultRequestHeaders.Remove("role");

        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync(url, Ct)).StatusCode);
    }

    private async Task<PantryDto> PantryAsync(string path, AmountDto? amount = null)
    {
        var response = await _http.PutAsJsonAsync($"api/pantry/{path}", amount, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PantryDto>(Ct))!;
    }

    private async Task<ShoppingListDto> TickAsync(string url, string key, string? tick)
    {
        var response = await _http.PutAsJsonAsync($"{url}/ticks", new ShoppingTickDto(key, tick), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ShoppingListDto>(Ct))!;
    }

    private sealed class RoleFromHeader(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity([new("sub", "anna"), new("role", Request.Headers["role"].ToString())],
                Scheme.Name, "sub", "role");
            return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class Households : IHouseholdRepository
    {
        private Household? _only;

        public Task<Household?> FindByMemberAsync(string userId, CancellationToken ct = default) => Task.FromResult(_only);

        public Task<Household?> FindAsync(Guid id, CancellationToken ct = default) => Task.FromResult(_only);

        public Task<Household?> FindByInvitationAsync(string codeHash, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> TryTakeInvitationAsync(Guid householdId, string codeHash, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> TryAddAsync(Household household, CancellationToken ct = default)
        {
            _only = household;
            return Task.FromResult(true);
        }

        public Task SaveAsync(Household household, CancellationToken ct = default) => TryAddAsync(household, ct);
    }

    private sealed class Plans : IWeekPlanRepository
    {
        private readonly Dictionary<IsoWeek, WeekPlan> _plans = [];

        public Task<WeekPlan?> FindAsync(Guid householdId, IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult(_plans.GetValueOrDefault(week));

        public Task<IReadOnlyList<WeekPlan>> ListBeforeAsync(
            Guid householdId, IsoWeek week, int count, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<WeekPlan>>([.. _plans.Values.Where(p => week.WeeksSince(p.Week) > 0)]);

        public Task SaveAsync(WeekPlan plan, CancellationToken ct = default)
        {
            _plans[plan.Week] = plan;
            return Task.CompletedTask;
        }
    }

    private sealed class Records : IRecipeRecordRepository
    {
        public Task<IReadOnlyList<RecipeRecord>> ListAsync(Guid householdId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RecipeRecord>>([]);

        public Task SaveAsync(RecipeRecord record, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class PantryItems : IPantryRepository
    {
        private readonly Dictionary<string, PantryItem> _items = [];

        public Task<IReadOnlyList<PantryItem>> ListAsync(Guid householdId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PantryItem>>([.. _items.Values]);

        public Task SaveAsync(PantryItem item, CancellationToken ct = default)
        {
            _items[item.IngredientId] = item;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(Guid householdId, string ingredientId, CancellationToken ct = default)
        {
            _items.Remove(ingredientId);
            return Task.CompletedTask;
        }
    }

    private sealed class Ticks : IShoppingTickRepository
    {
        private readonly Dictionary<string, Tick> _ticks = [];

        public Task<IReadOnlyDictionary<string, Tick>> ListAsync(
            Guid householdId, IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<string, Tick>>(_ticks);

        public Task SaveAsync(Guid householdId, IsoWeek week, string key, Tick tick, CancellationToken ct = default)
        {
            _ticks[key] = tick;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(Guid householdId, IsoWeek week, string key, CancellationToken ct = default)
        {
            _ticks.Remove(key);
            return Task.CompletedTask;
        }
    }

    private sealed class SentLines : ISentNoteLineRepository
    {
        private readonly Dictionary<string, IReadOnlyList<Amount>> _lines = [];

        public Task<IReadOnlyDictionary<string, IReadOnlyList<Amount>>> ListAsync(
            Guid householdId, IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<Amount>>>(_lines);

        public Task SaveAsync(Guid householdId, IsoWeek week,
            IReadOnlyDictionary<string, IReadOnlyList<Amount>> lines, CancellationToken ct = default)
        {
            foreach (var (key, amounts) in lines) _lines[key] = amounts;
            return Task.CompletedTask;
        }
    }

    private sealed class OneMenu : IWeekMenuRepository
    {
        public Task<IReadOnlyList<WeekMenu>> AllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<WeekMenu>>([new(IsoWeek.Of(DateTimeOffset.UtcNow),
                [new("d", "Curry", new Uri("https://example.com/"), Curry.Id, null)])]);

        public Task<WeekMenu?> FindAsync(IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult<WeekMenu?>(null);

        public Task SaveAsync(WeekMenu menu, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class OneRecipe : IRecipeRepository
    {
        public Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(id == Curry.Id ? new SyncedRecipe(Curry, null, []) : null);

        public Task<IReadOnlyList<Recipe>> ListAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Recipe>>([Curry]);

        public Task<IReadOnlyList<Recipe>> BrowsableAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Recipe>>([Curry]);

        public Task<IReadOnlyList<Recipe>> OwnAsync(Guid householdId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Recipe>>([]);

        public Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default) =>
            Task.FromResult<SyncedRecipe?>(null);

        public Task<IReadOnlyList<Guid>> OutdatedAsync(int parserVersion, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
