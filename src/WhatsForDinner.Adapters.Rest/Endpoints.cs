using WhatsForDinner.Application.Pantry;
using System.Security.Claims;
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

        api.MapGet("/operator", (OperatorOptions options) =>
            options.ToDto() is { } known ? Results.Ok(known) : Results.NotFound());

        // asked by a user without the role; the first time starts the trial
        api.MapGet("/access", async (ClaimsPrincipal user, CheckAccess access) =>
        {
            var found = await access.CheckAsync(user);
            return new AccessDto(found.MayUse, found.Until);
        }).RequireAuthorization(p => p.RequireClaim("sub"));

        var premium = api.MapGroup("").RequireAuthorization(Auth.Premium)
            .AddEndpointFilter(CurrentHousehold.EnterAsync);

        MapHousehold(premium.MapGroup("/household"));
        // not in the group that enters the own household first: who joins would get one only to leave it
        api.MapPost("/invitations/join", async (JoinInvitationDto body, ClaimsPrincipal user, JoinHousehold join,
            CancellationToken ct) =>
        {
            await join.ExecuteAsync(user.UserId(), user.DisplayName(), body.Code, ct);
            return Results.NoContent();
        }).RequireAuthorization(Auth.Premium);
        premium.MapGroup("/recipes").MapRecipes();
        premium.MapGroup("/weeks").MapWeeks();
        premium.MapGroup("/pantry").MapPantry();
        premium.MapGroup("/push").MapPush();
        premium.MapGet("/ingredients", async (GetIngredients get, GetIngredientPictures pictures, RecipeFileLinks links,
            CancellationToken ct) =>
        {
            var picture = await pictures.ByIdAsync(links, ct);
            return (await get.ExecuteAsync(ct)).Select(i => new IngredientChoiceDto(i.Id, i.Name, i.Aliases,
                i.Pack is { } pack ? new AmountDto(pack.Value, pack.Unit.Code) : null,
                i.Aisle != Aisle.NotBought && !i.IsMixed, picture(i.Id),
                i.Aisle.ToString(), i.CanBeBasic));
        });

        premium.MapGet("/ingredients/filters", async (GetIngredientFilters get, CancellationToken ct) =>
            (await get.ExecuteAsync(ct)).Select(c => new IngredientChoiceDto(c.Key, c.Name, c.Aliases)));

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

        MapMembers(household);
        MapMerges(household);
    }

    /// <summary>Ingredients the household treats as one.</summary>
    private static void MapMerges(RouteGroupBuilder household)
    {
        household.MapGet("/merges", async (CurrentHousehold current, GetMerges get, CancellationToken ct) =>
            (await get.ExecuteAsync(current.Id, ct))
            .Select(m => new MergeDto(m.Source.Id, m.Source.Name, m.Target.Id, m.Target.Name)));

        household.MapGet("/merges/{sourceId}/warning", async (string sourceId, string target, PreviewMerge preview,
            CancellationToken ct) =>
        {
            var warning = await preview.ExecuteAsync(sourceId, target, ct);
            return new MergeWarningDto([.. warning.Allergens.Select(a => a.ToString())], warning.LostDiet?.ToString());
        });

        household.MapPut("/merges/{sourceId}", async (string sourceId, MergeIntoDto body, CurrentHousehold current,
            MergeIngredients merge, CancellationToken ct) =>
        {
            await merge.ExecuteAsync(current.Id, sourceId, body.TargetId, ct);
            return Results.NoContent();
        });

        household.MapDelete("/merges/{sourceId}", async (string sourceId, CurrentHousehold current,
            SplitIngredient split, CancellationToken ct) =>
        {
            await split.ExecuteAsync(current.Id, sourceId, ct);
            return Results.NoContent();
        });
    }

    private static void MapMembers(RouteGroupBuilder household)
    {
        household.MapGet("/members", async (CurrentHousehold current, ClaimsPrincipal user, GetHousehold get,
            CancellationToken ct) => ToDto(await get.ExecuteAsync(current.Id, ct), user));

        // the id in the body: addresses end up in logs
        household.MapPost("/members/remove", async (CurrentHousehold current, ClaimsPrincipal user,
                RemoveMemberDto body, RemoveMember remove, CancellationToken ct) =>
            ToDto(await remove.ExecuteAsync(current.Id, user.UserId(), body.Id, ct), user));

        household.MapPost("/invitations", async (CurrentHousehold current, InviteToHousehold invite,
            CancellationToken ct) =>
        {
            var invitation = await invite.ExecuteAsync(current.Id, ct);
            return new InvitationDto(invitation.Code, invitation.ExpiresAt);
        });
    }

    private static MembersDto ToDto(Household household, ClaimsPrincipal user) => new(
        [.. household.Members.Select(m => new MemberDto(m.UserId, m.Name, m.UserId == user.UserId()))]);

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("/sync", async (GetLatestSyncRun latest, CancellationToken ct) =>
            new SyncStatusDto(await latest.ExecuteAsync(ct) is { } run ? ToDto(run) : null));

        admin.MapPost("/sync", (RequestWeekMenuSync request) =>
        {
            request.Execute();
            return Results.Accepted();
        });

        admin.MapGet("/archive", async (GetArchiveStatus status, CancellationToken ct) =>
            ToDto(await status.ExecuteAsync(ct)));

        admin.MapPost("/archive/start", async (StartArchiveSync start, GetArchiveStatus status, CancellationToken ct) =>
        {
            await start.ExecuteAsync(ct);
            return ToDto(await status.ExecuteAsync(ct));
        });

        admin.MapPost("/archive/stop", async (StopArchiveSync stop, GetArchiveStatus status, CancellationToken ct) =>
        {
            await stop.ExecuteAsync(ct);
            return ToDto(await status.ExecuteAsync(ct));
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
    public static T Parse<T>(string code, DomainError unknown) where T : struct, Enum =>
        Enum.GetNames<T>().Contains(code) ? Enum.Parse<T>(code) : throw new DomainException(unknown);

    private static SyncRunDto ToDto(SyncRun r) => new(r.StartedAt, r.FinishedAt, r.State.ToString(), r.Weeks, r.Dishes,
        r.PagesRead, r.NewRecipes, r.ChangedRecipes, r.Failures, r.Failed);

    private static ArchiveStatusDto ToDto(ArchiveStatus s) => new(s.Sync.State.ToString(), s.CanStart, s.CanStop,
        s.Sync.StartedAt, s.Sync.UpdatedAt, s.Counts.Total, s.Counts.Done, s.Counts.Failed, s.Counts.Gone,
        s.FreeBytes, s.KeepFreeBytes);

    private static UnknownIngredientsDto ToDto(UnknownIngredients u) =>
        new(u.Names, [.. u.Unknown.Select(i => new UnknownIngredientDto(i.Name, i.MissingParts, i.Recipes))]);
}
