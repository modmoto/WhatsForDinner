using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Adapters.WebPush;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Tests;

public sealed class DietProfileEndpointsTests : IAsyncLifetime
{
    private const string Url = "api/household/diet-profile";
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var mongo = new MongoOptions { ConnectionString = "mongodb://127.0.0.1:1" }; // never asked
        builder.Services.AddApplication().AddBasket().AddStrictJson().AddIngredients()
            .AddRecipeFiles(new FilesOptions { Path = Path.GetTempPath() }).AddMongo(mongo).AddMongoSyncQueue(mongo)
            .AddSingleton(new WebPushOptions())
            .AddSingleton(new OperatorOptions())
            .AddSingleton<IHouseholdRepository, Households>()
            .AddSingleton<IRecipeRepository, NoRecipes>()
            .AddSingleton<ITrialRepository, Trials>()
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
    public async Task A_new_household_eats_everything()
    {
        var profile = await _http.GetFromJsonAsync<DietProfileDto>(Url, Ct);

        Assert.Equivalent(new DietProfileDto(null, [], false, []), profile, strict: true);
    }

    [Fact]
    public async Task A_changed_profile_is_kept()
    {
        var profile = new DietProfileDto("Vegetarian", ["Milk", "Nuts"], true, ["olivenoel", "salz"]);

        (await _http.PutAsJsonAsync(Url, profile, Ct)).EnsureSuccessStatusCode();

        Assert.Equivalent(profile, await _http.GetFromJsonAsync<DietProfileDto>(Url, Ct), strict: true);
    }

    [Theory]
    [InlineData("Carnivore", "Milk", "salz", "DietUnknown")]
    [InlineData("1", "Milk", "salz", "DietUnknown")]
    [InlineData("Vegan", "Moon", "salz", "AllergenUnknown")]
    [InlineData("Vegan", "Milk, Eggs", "salz", "AllergenUnknown")]
    [InlineData("Vegan", "Milk", "moon-dust", "IngredientUnknown")]
    public async Task Refuses_what_it_does_not_know(string diet, string allergy, string neverEat, string code)
    {
        var response = await _http.PutAsJsonAsync(Url, new DietProfileDto(diet, [allergy], false, [neverEat]), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ErrorDto>(Ct))!.Code);
        Assert.Null((await _http.GetFromJsonAsync<DietProfileDto>(Url, Ct))!.Diet);
    }

    [Theory]
    [InlineData("""{"diet":null,"avoidTraces":false,"neverEat":[]}""")]
    [InlineData("""{"diet":null,"allergies":null,"avoidTraces":false,"neverEat":[]}""")]
    public async Task Refuses_a_body_without_allergies(string body) =>
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _http.PutAsync(Url, new StringContent(body, Encoding.UTF8, "application/json"), Ct)).StatusCode);

    [Fact]
    public async Task Offers_the_ingredients_to_choose_from() =>
        Assert.Contains(await _http.GetFromJsonAsync<IngredientChoiceDto[]>("api/ingredients", Ct) ?? [],
            i => i is { Id: "salz", Name: "Salz" });

    [Theory]
    [InlineData(Url)]
    [InlineData("api/ingredients")]
    public async Task Needs_the_premium_role_after_the_trial(string url)
    {
        ((Trials)_app.Services.GetRequiredService<ITrialRepository>()).StartedAt = DateTimeOffset.UtcNow - Trial.Duration;
        _http.DefaultRequestHeaders.Remove("role");

        Assert.Equal(HttpStatusCode.Forbidden, (await _http.GetAsync(url, Ct)).StatusCode);
    }

    private sealed class NoRecipes : IRecipeRepository
    {
        public Task<IReadOnlyList<Recipe>> BrowsableAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Recipe>>([]);

        public Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<Recipe>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> OutdatedAsync(int parserVersion, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> SourceIdsAsync(CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<Recipe>> OwnAsync(Guid householdId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();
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
}
