using Microsoft.AspNetCore.Authentication;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Rest;

internal static class Endpoints
{
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/auth-config", (AuthOptions auth) => new AuthConfigDto(auth.Authority, auth.ClientId,
            ["openid", "profile", "email", "roles", auth.Audience, "offline_access"])); // a refresh token

        var premium = api.MapGroup("").RequireAuthorization(Auth.Premium)
            .AddEndpointFilter(CurrentHousehold.EnterAsync);

        MapHousehold(premium.MapGroup("/household"));
        premium.MapGroup("/recipes").MapRecipes();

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
            ToDto((await change.ExecuteAsync(current.Id, body.DishesPerWeek, body.DefaultServings, body.ProposalCount, ct))
                .Settings));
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
        new(s.DishesPerWeek, s.DefaultServings, s.ProposalCount);

    private static SyncRunDto ToDto(SyncRun r) => new(r.StartedAt, r.FinishedAt, r.State.ToString(), r.Weeks, r.Dishes,
        r.PagesRead, r.NewRecipes, r.ChangedRecipes, r.Failures, r.Failed);

    private static UnknownIngredientsDto ToDto(UnknownIngredients u) =>
        new(u.Names, [.. u.Unknown.Select(i => new UnknownIngredientDto(i.Name, i.MissingParts, i.Recipes))]);
}
