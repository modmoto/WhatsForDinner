using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

public sealed record DishView(Recipe Recipe, int Servings, bool IsSkipped);

/// <summary>Alternatives: the proposals not picked, none once the week is over.</summary>
public sealed record WeekPlanView(
    IsoWeek Week, bool IsOver, bool HasMenu, IReadOnlyList<DishView> Dishes, IReadOnlyList<Recipe> Alternatives,
    IReadOnlyList<DishWish> Mix, bool HasOwnMix, IReadOnlyList<DishWish> UnfilledWishes)
{
    internal static WeekPlanView Of(WeekPlan plan, IEnumerable<Recipe> recipes, bool isOver, bool hasMenu)
    {
        var byId = recipes.Where(r => r.IsVisibleTo(plan.HouseholdId)).ToDictionary(r => r.Id);
        var picked = plan.Dishes.Select(d => d.RecipeId).ToHashSet();
        return new WeekPlanView(plan.Week, isOver, hasMenu,
            [
                .. plan.Dishes.Where(d => byId.ContainsKey(d.RecipeId))
                    .Select(d => new DishView(byId[d.RecipeId], d.Servings, d.IsSkipped)),
            ],
            isOver ? [] : [.. plan.Proposals.Where(id => !picked.Contains(id) && byId.ContainsKey(id)).Select(id => byId[id])],
            plan.Mix, plan.HasOwnMix, plan.UnfilledWishes);
    }

    internal static WeekPlanView Of(OpenPlan open) =>
        Of(open.Plan, open.Request.Recipes, isOver: false, hasMenu: open.Request.Menu is not null);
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
        return WeekPlanView.Of(plan, found, isOver: true, await menus.FindAsync(week, ct) is not null);
    }
}

public sealed class SwapDish(OpenWeekPlan open, IWeekPlanRepository plans)
{
    public async Task<WeekPlanView> ExecuteAsync(
        Guid householdId, IsoWeek week, Guid recipeId, Guid proposalId, CancellationToken ct = default)
    {
        var current = await open.ExecuteAsync(householdId, week, ct);
        current.Plan.Swap(recipeId, proposalId);
        await plans.SaveAsync(current.Plan, ct);
        return WeekPlanView.Of(current);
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
