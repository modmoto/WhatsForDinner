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
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public sealed class WeekEndpointsTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var mongo = new MongoOptions { ConnectionString = "mongodb://127.0.0.1:1" }; // never asked
        builder.Services.AddApplication().AddStrictJson().AddIngredients().AddMongo(mongo).AddMongoSyncQueue(mongo)
            .AddSingleton<IHouseholdRepository, Households>()
            .AddSingleton<IWeekPlanRepository, Plans>()
            .AddSingleton<IWeekMenuRepository, NoMenus>()
            .AddSingleton<IRecipeRepository, NoRecipes>()
            .AddAppAuth(new AuthOptions(), development: true)
            .AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, RoleFromHeader>("test", null);
        _app = builder.Build();
        _app.UseDomainErrors();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapApi();
        await _app.StartAsync(Ct);
        _http = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
        _http.DefaultRequestHeaders.Add("role", Roles.Premium);
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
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
    [InlineData("swap", """{"recipeId":"00000000-0000-0000-0000-000000000001"}""", "DishNotPlanned")]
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
    public async Task A_past_week_never_planned_is_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("api/weeks/2020/1", Ct)).StatusCode);

    [Theory]
    [InlineData("api/weeks")]
    [InlineData("api/weeks/2026/52")]
    public async Task Needs_the_premium_role(string url)
    {
        _http.DefaultRequestHeaders.Remove("role");

        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync(url, Ct)).StatusCode);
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
            Task.FromResult<IReadOnlyList<WeekPlan>>([]);

        public Task SaveAsync(WeekPlan plan, CancellationToken ct = default)
        {
            _plans[plan.Week] = plan;
            return Task.CompletedTask;
        }
    }

    private sealed class NoMenus : IWeekMenuRepository
    {
        public Task<IReadOnlyList<WeekMenu>> AllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<WeekMenu>>([]);

        public Task<WeekMenu?> FindAsync(IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult<WeekMenu?>(null);

        public Task SaveAsync(WeekMenu menu, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class NoRecipes : IRecipeRepository
    {
        public Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<SyncedRecipe?>(null);

        public Task<IReadOnlyList<Recipe>> ListAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Recipe>>([]);

        public Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default) =>
            Task.FromResult<SyncedRecipe?>(null);

        public Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
