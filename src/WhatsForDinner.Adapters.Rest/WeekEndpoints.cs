using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Notifications;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class WeekEndpoints
{
    public static void MapWeeks(this RouteGroupBuilder weeks)
    {
        weeks.MapGet("/", (GetOpenWeeks get) => get.Execute().Select(w => new WeekDto(w.Year, w.Week)));

        weeks.MapGet("/booklets", (CurrentHousehold current, GetOpenWeeks get, RecipeFileLinks links) =>
            links.LinksFor(current.Id, get.Execute()));

        var week = weeks.MapGroup("/{year:int}/{number:int}");

        week.MapGet("/", async (int year, int number, CurrentHousehold current, GetWeekPlan get,
                GetRecipeBadges badges, RecipeFileLinks links, IRecipePictures pictures,
                CancellationToken ct) =>
            Result(await get.ExecuteAsync(current.Id, new IsoWeek(year, number), ct), links, pictures,
                await badges.ExecuteAsync(current.Id, ct)));

        week.MapPut("/seen", async (int year, int number, CurrentHousehold current, MarkWeekSeen seen,
            CancellationToken ct) =>
        {
            await seen.ExecuteAsync(current.Id, new IsoWeek(year, number), ct);
            return Results.NoContent();
        });

        week.MapPut("/mix", async (int year, int number, WeekMixDto body, CurrentHousehold current,
                ChangeMixOfWeek change, GetRecipeBadges badges, RecipeFileLinks links,
                IRecipePictures pictures, CancellationToken ct) =>
            ToDto(await change.ExecuteAsync(current.Id, new IsoWeek(year, number),
                body.Mix is null ? null : Endpoints.ParseMix(body.Mix), ct), links, pictures,
                await badges.ExecuteAsync(current.Id, ct)));

        week.MapGroup("/shopping-list").MapShoppingList();

        var dish = week.MapGroup("/dishes/{recipeId:guid}");

        dish.MapPut("/", async (int year, int number, Guid recipeId, PlanDishDto body, CurrentHousehold current,
                PlanDish plan, GetRecipeBadges badges, RecipeFileLinks links, IRecipePictures pictures,
                CancellationToken ct) =>
            Result(await plan.ExecuteAsync(current.Id, new IsoWeek(year, number), recipeId, body.InsteadOf, ct), links, pictures,
                await badges.ExecuteAsync(current.Id, ct)));

        dish.MapPut("/skipped", async (int year, int number, Guid recipeId, SkippedDto body,
                CurrentHousehold current, SkipDish skip, GetRecipeBadges badges, RecipeFileLinks links,
                IRecipePictures pictures, CancellationToken ct) =>
            Result(await skip.ExecuteAsync(current.Id, new IsoWeek(year, number), recipeId, body.IsSkipped, ct), links, pictures,
                await badges.ExecuteAsync(current.Id, ct)));
    }

    private static IResult Result(
        WeekPlanView? view, RecipeFileLinks links, IRecipePictures pictures, Func<Recipe, CardMark> mark) =>
        view is null ? Results.NotFound() : Results.Ok(ToDto(view, links, pictures, mark));

    private static WeekPlanDto ToDto(
        WeekPlanView view, RecipeFileLinks links, IRecipePictures pictures, Func<Recipe, CardMark> mark) => new(
        view.Week.Year, view.Week.Week, view.IsOver, view.HasMenu,
        [
            .. view.Dishes.Select(d =>
                new PlannedDishDto(RecipeEndpoints.ToCard(d.Recipe, links, pictures, mark), d.Servings, d.IsSkipped, d.IsChosen)),
        ],
        [
            .. view.Proposals.Select(a => new ProposalDto(RecipeEndpoints.ToCard(a.Recipe, links, pictures, mark),
                [.. a.Wishes.Select(w => w.ToString())])),
        ],
        [.. view.Mix.Select(w => w.ToString())], view.HasOwnMix,
        [.. view.UnfilledWishes.Select(w => w.ToString())], view.MissingDishes, view.Hidden);
}
