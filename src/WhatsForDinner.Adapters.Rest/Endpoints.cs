using Microsoft.AspNetCore.Authentication;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class Endpoints
{
    /// <summary>A body with a missing field is refused instead of being read as "nothing set".</summary>
    public static IServiceCollection AddStrictJson(this IServiceCollection services) =>
        services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.RespectRequiredConstructorParameters = true;
            o.SerializerOptions.RespectNullableAnnotations = true;
        });

    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/auth-config", (AuthOptions auth) => new AuthConfigDto(auth.Authority, auth.ClientId,
            ["openid", "profile", "email", "roles", auth.Audience, "offline_access"])); // a refresh token

        var premium = api.MapGroup("").RequireAuthorization(Auth.Premium)
            .AddEndpointFilter(CurrentHousehold.EnterAsync);

        MapHousehold(premium.MapGroup("/household"));
        premium.MapGroup("/recipes").MapRecipes();
        premium.MapGroup("/weeks").MapWeeks();
        premium.MapGet("/ingredients", async (GetIngredients get, CancellationToken ct) =>
            (await get.ExecuteAsync(ct)).Select(i => new IngredientChoiceDto(i.Id, i.Name, i.Aliases)));

        // signing out also closes the dashboard in this browser; needs no sign-in, it only takes away
        api.MapDelete("/dashboard-session", async (HttpContext context) =>
        {
            await context.SignOutAsync(Auth.Dashboard);
            return Results.NoContent();
        });

        MapAdmin(api.MapGroup("/admin").RequireAuthorization(Auth.Admin));
    }

    private static void MapHousehold(RouteGroupBuilder household)
    {
        household.MapGet("/", async (CurrentHousehold current, GetHousehold get, CancellationToken ct) =>
            ToDto((await get.ExecuteAsync(current.Id, ct)).Settings));

        household.MapPut("/settings", async (CurrentHousehold current, HouseholdSettingsDto body,
            ChangeHouseholdSettings change, CancellationToken ct) =>
            ToDto((await change.ExecuteAsync(current.Id, body.DishesPerWeek, body.DefaultServings, body.ProposalCount,
                ParseMix(body.Mix), ct)).Settings));

        household.MapGet("/diet-profile", async (CurrentHousehold current, GetHousehold get, CancellationToken ct) =>
            ToDto((await get.ExecuteAsync(current.Id, ct)).DietProfile));

        household.MapPut("/diet-profile", async (CurrentHousehold current, DietProfileDto body,
            ChangeDietProfile change, CancellationToken ct) =>
            ToDto((await change.ExecuteAsync(current.Id, ToDomain(body), ct)).DietProfile));
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("/sync", async (GetLatestSyncRun latest, CancellationToken ct) =>
            new SyncStatusDto(await latest.ExecuteAsync(ct) is { } run ? ToDto(run) : null));

        admin.MapPost("/sync", (RequestWeekMenuSync request) =>
        {
            request.Execute();
            return Results.Accepted();
        });

        admin.MapGet("/unknown-ingredients", async (GetUnknownIngredients get, CancellationToken ct) =>
            ToDto(await get.ExecuteAsync(ct)));

        // lets this browser open /hangfire for a while
        admin.MapPost("/dashboard-session", async (HttpContext context) =>
        {
            await context.SignInAsync(Auth.Dashboard, Auth.ForDashboard(context.User));
            return Results.NoContent();
        });
    }

    private static HouseholdSettingsDto ToDto(HouseholdSettings s) =>
        new(s.DishesPerWeek, s.DefaultServings, s.ProposalCount, [.. s.Mix.Select(w => w.ToString())]);

    public static IReadOnlyList<DishWish> ParseMix(IReadOnlyList<string> mix) =>
        [.. mix.Select(w => Parse<DishWish>(w, DomainError.DishWishUnknown))];

    private static DietProfileDto ToDto(DietProfile p) => new(p.Diet?.ToString(),
        [.. p.Allergies.Order().Select(a => a.ToString())], p.AvoidTraces, [.. p.NeverEat.Order()]);

    private static DietProfile ToDomain(DietProfileDto d) => new(
        d.Diet is null ? null : Parse<Diet>(d.Diet, DomainError.DietUnknown),
        d.Allergies.Select(a => Parse<Allergen>(a, DomainError.AllergenUnknown)), d.AvoidTraces, d.NeverEat);

    /// <summary>Only the exact names: Enum.Parse would also take numbers and lists.</summary>
    private static T Parse<T>(string code, DomainError unknown) where T : struct, Enum =>
        Enum.GetNames<T>().Contains(code) ? Enum.Parse<T>(code) : throw new DomainException(unknown);

    private static SyncRunDto ToDto(SyncRun r) => new(r.StartedAt, r.FinishedAt, r.State.ToString(), r.Weeks, r.Dishes,
        r.PagesRead, r.NewRecipes, r.ChangedRecipes, r.Failures, r.Failed);

    private static UnknownIngredientsDto ToDto(UnknownIngredients u) =>
        new(u.Names, [.. u.Unknown.Select(i => new UnknownIngredientDto(i.Name, i.MissingParts, i.Recipes))]);
}
