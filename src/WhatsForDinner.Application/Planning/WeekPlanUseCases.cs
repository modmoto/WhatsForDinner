using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

public sealed record DishView(Recipe Recipe, int Servings, bool IsSkipped, bool IsChosen);

/// <summary>With the wishes of a mix it fulfils.</summary>
public sealed record ProposalView(Recipe Recipe, IReadOnlyList<DishWish> Wishes);

/// <summary>
/// Proposals: what to choose from, in an order that choosing does not change, none once the week is over. Hidden: how
/// many dishes of the menu the diet profile does not allow. MissingDishes: how many fewer than the dishes
/// per week could be planned, none once the week is over.
/// </summary>
public sealed record WeekPlanView(
    IsoWeek Week, bool IsOver, bool HasMenu, IReadOnlyList<DishView> Dishes,
    IReadOnlyList<ProposalView> Proposals, IReadOnlyList<DishWish> Mix, bool HasOwnMix,
    IReadOnlyList<DishWish> UnfilledWishes, int MissingDishes, int Hidden)
{
    public static readonly IReadOnlyList<int> ServingChoices = [.. Enumerable.Range(1, HouseholdSettings.MaxServings)];

    internal static WeekPlanView OfPast(WeekPlan plan, IEnumerable<Recipe> recipes, bool hasMenu) =>
        new(plan.Week, true, hasMenu, DishesOf(plan, VisibleTo(plan, recipes)), [], plan.Mix, plan.HasOwnMix,
            plan.UnfilledWishes, 0, 0);

    internal static WeekPlanView Of(OpenPlan open)
    {
        var (plan, request) = (open.Plan, open.Request);
        var byId = VisibleTo(plan, request.Recipes);
        var menu = request.Menu?.Entries.Select(e => e.RecipeId).OfType<Guid>().ToHashSet() ?? [];
        var hidden = byId.Values.Count(r => menu.Contains(r.Id)
            && !request.Household.DietProfile.Allows(r.Content, request.Catalogue));
        var dishes = DishesOf(plan, byId);
        return new WeekPlanView(plan.Week, false, request.Menu is not null, dishes,
            [
                .. plan.Proposals.Where(byId.ContainsKey).Select(id =>
                    new ProposalView(byId[id],
                        [.. Enum.GetValues<DishWish>().Where(w => w.IsMetBy(byId[id].Content, request.Catalogue))])),
            ],
            plan.Mix, plan.HasOwnMix, plan.UnfilledWishes,
            Math.Max(request.Household.Settings.DishesPerWeek - dishes.Count, 0), hidden);
    }

    private static Dictionary<Guid, Recipe> VisibleTo(WeekPlan plan, IEnumerable<Recipe> recipes) =>
        recipes.Where(r => r.IsVisibleTo(plan.HouseholdId)).ToDictionary(r => r.Id);

    private static List<DishView> DishesOf(WeekPlan plan, Dictionary<Guid, Recipe> byId) =>
    [
        .. plan.Dishes.Where(d => byId.ContainsKey(d.RecipeId))
            .Select(d => new DishView(byId[d.RecipeId], d.Servings, d.IsSkipped, d.IsChosen)),
    ];
}

/// <summary>The weeks that can be planned, this one first.</summary>
public sealed class GetOpenWeeks(IClock clock)
{
    public IReadOnlyList<IsoWeek> Execute() => WeekPlan.OpenWeeks(clock.Now);
}

public sealed class GetWeekPlan(
    OpenWeekPlan open, IWeekPlanRepository plans, IRecipeRepository recipes, IWeekMenuRepository menus, IClock clock)
{
    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<WeekPlanView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (!week.Exists || week.WeeksSince(IsoWeek.Of(clock.Now)) >= 0)
            return WeekPlanView.Of(await open.ExecuteAsync(householdId, week, ct));

        if (await plans.FindAsync(householdId, week, ct) is not { } plan) return null;
        var found = await recipes.ListAsync([.. plan.Dishes.Select(d => d.RecipeId)], ct);
        return WeekPlanView.OfPast(plan, found, await menus.FindAsync(week, ct) is not null);
    }
}

/// <summary>Plans any recipe the household can see, also one that was not proposed.</summary>
public sealed class PlanDish(OpenWeekPlan open, IWeekPlanRepository plans, IRecipeRepository recipes)
{
    /// <summary>
    /// InsteadOf: the dish to give up in a week whose dishes are all chosen. Null: there is no such recipe for this
    /// household.
    /// </summary>
    public async Task<WeekPlanView?> ExecuteAsync(
        Guid householdId, IsoWeek week, Guid recipeId, Guid? insteadOf, CancellationToken ct = default)
    {
        if ((await recipes.FindAsync(recipeId, ct))?.Recipe is not { } recipe || !recipe.IsVisibleTo(householdId))
            return null;
        var current = await open.ExecuteAsync(householdId, week, ct);
        current.Plan.Add(recipe, current.Request, insteadOf);
        await plans.SaveAsync(current.Plan, ct);
        // again: a recipe that was not proposed changes what the other dishes are computed from
        return WeekPlanView.Of(await open.ExecuteAsync(householdId, week, ct));
    }
}

public sealed class ChangeDishServings(OpenWeekPlan open, IWeekPlanRepository plans)
{
    public async Task<WeekPlanView> ExecuteAsync(
        Guid householdId, IsoWeek week, Guid recipeId, int servings, CancellationToken ct = default)
    {
        var current = await open.ExecuteAsync(householdId, week, ct);
        current.Plan.ChangeServings(recipeId, servings);
        await plans.SaveAsync(current.Plan, ct);
        return WeekPlanView.Of(current);
    }
}

/// <summary>Also possible for a week that is over.</summary>
public sealed class SkipDish(GetWeekPlan get, OpenWeekPlan open, IWeekPlanRepository plans, IClock clock)
{
    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<WeekPlanView?> ExecuteAsync(
        Guid householdId, IsoWeek week, Guid recipeId, bool isSkipped, CancellationToken ct = default)
    {
        var isOver = week.Exists && week.WeeksSince(IsoWeek.Of(clock.Now)) < 0;
        var plan = isOver
            ? await plans.FindAsync(householdId, week, ct)
            : (await open.ExecuteAsync(householdId, week, ct)).Plan;
        if (plan is null) return null;
        plan.Skip(recipeId, isSkipped);
        await plans.SaveAsync(plan, ct);
        return await get.ExecuteAsync(householdId, week, ct);
    }
}

public sealed class ChangeMixOfWeek(OpenWeekPlan open, IWeekPlanRepository plans)
{
    /// <summary>Mix null: the general one of the household again.</summary>
    public async Task<WeekPlanView> ExecuteAsync(
        Guid householdId, IsoWeek week, IReadOnlyList<DishWish>? mix, CancellationToken ct = default)
    {
        var current = await open.ExecuteAsync(householdId, week, ct);
        current.Plan.Change(mix, current.Request, current.Earlier);
        await plans.SaveAsync(current.Plan, ct);
        return WeekPlanView.Of(current);
    }
}
