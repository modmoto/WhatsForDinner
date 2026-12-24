using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Shopping;

public sealed record ShoppingListView(IsoWeek Week, bool IsOver, ShoppingList List);

/// <summary>Calculated from the plan each time; only the ticks are stored.</summary>
public sealed class GetShoppingList(
    GetWeekPlan plans, IIngredientRepository ingredients, IShoppingTickRepository ticks)
{
    // until there is a pantry
    private static readonly Dictionary<string, IReadOnlyList<Amount>> NothingAtHome = [];

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<ShoppingListView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await plans.ExecuteAsync(householdId, week, ct) is not { } plan) return null;
        var needed = plan.Dishes.Where(d => !d.IsSkipped).SelectMany(d => d.Recipe.IngredientsFor(d.Servings));
        return new ShoppingListView(week, plan.IsOver, ShoppingList.For(needed, await ingredients.LoadAsync(ct),
            NothingAtHome, await ticks.ListAsync(householdId, week, ct)));
    }
}

public sealed class TickShoppingItem(
    GetShoppingList get, IShoppingTickRepository ticks, IWeekPlanRepository plans)
{
    /// <summary>State null: open again. Returns null for a week that is over and was never planned.</summary>
    public async Task<ShoppingListView?> ExecuteAsync(
        Guid householdId, IsoWeek week, string key, TickState? state, CancellationToken ct = default)
    {
        if (await get.ExecuteAsync(householdId, week, ct) is not { } view) return null;
        if (state is { } ticked)
        {
            var tick = view.List.TickFor(key, ticked);
            // what was bought for a dish must not be swapped away by a new menu
            if (ticked == TickState.Bought && !view.IsOver) await ChooseDishesAsync(householdId, week, ct);
            await ticks.SaveAsync(householdId, week, key, tick, ct);
        }
        else
        {
            await ticks.RemoveAsync(householdId, week, key, ct);
        }

        return view with { List = view.List.With(key, state) };
    }

    private async Task ChooseDishesAsync(Guid householdId, IsoWeek week, CancellationToken ct)
    {
        if (await plans.FindAsync(householdId, week, ct) is { } plan && plan.ChooseAll())
            await plans.SaveAsync(plan, ct);
    }
}
