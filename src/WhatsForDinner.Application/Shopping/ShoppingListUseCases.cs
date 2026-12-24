using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Shopping;

public sealed record ShoppingListView(IsoWeek Week, bool IsOver, ShoppingList List);

/// <summary>Calculated from the plan each time; only the ticks are stored.</summary>
public sealed class GetShoppingList(
    GetWeekPlan plans, LoadPantry pantry, IShoppingTickRepository ticks)
{
    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<ShoppingListView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await plans.ExecuteAsync(householdId, week, ct) is not { } plan) return null;
        var needed = plan.Dishes.Where(d => !d.IsSkipped).SelectMany(d => d.Recipe.IngredientsFor(d.Servings));
        // after the plan: opening a week can create it
        var household = await pantry.ExecuteAsync(householdId, ct);
        // what was at home before a week that is over is not known any more
        var atHome = plan.IsOver ? [] : household.Stocks.ToDictionary(s => s.Ingredient.Id, s => s.Before(week));
        return new ShoppingListView(week, plan.IsOver, ShoppingList.For(needed, household.Catalogue, atHome,
            await ticks.ListAsync(householdId, week, ct)));
    }
}

/// <summary>A ticked staple of an open week also goes into the pantry: "bought" its pack, "have it" a full pack or enough for the plan.</summary>
public sealed class TickShoppingItem(
    GetShoppingList get, IShoppingTickRepository ticks, IWeekPlanRepository plans, LoadPantry load,
    IPantryRepository pantry, IClock clock)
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
            if (ticked == TickState.Bought && !view.IsOver) await plans.ChooseDishesAsync(householdId, week, ct);
            await ticks.SaveAsync(householdId, week, key, tick, ct);
        }
        else
        {
            await ticks.RemoveAsync(householdId, week, key, ct);
        }

        if (!view.IsOver) await PutIntoPantryAsync(householdId, week, key, state, ct);
        return await get.ExecuteAsync(householdId, week, ct);
    }

    private async Task PutIntoPantryAsync(
        Guid householdId, IsoWeek week, string key, TickState? state, CancellationToken ct)
    {
        var household = await load.ExecuteAsync(householdId, ct);
        if (household.Catalogue.Find(key) is not { IsStaple: true } staple) return;
        var isNew = household.Find(key) is null;
        if (isNew && state is null) return;

        var stock = household.StockOf(staple, Unit.Gram);
        stock.Item.TakeBack(week);
        if (state is not null)
        {
            var now = household.OpenWeeks[0];
            var value = state is TickState.Bought
                ? stock.PacksFor(week)?.Value ?? 0
                : stock.AtHome(now, stock.EnoughFor(household.OpenWeeks)) - stock.RestBefore(now);
            stock.Item.Add(week, value, clock.Now);
        }

        await pantry.KeepAsync(stock.Item, ct);
    }
}

public sealed class HandOverToBasket(IBasketHandover shop, GetShoppingList get, IWeekPlanRepository plans)
{
    /// <summary>Null: nothing left to buy.</summary>
    public BasketForm? FormFor(ShoppingListView view) =>
        view.List.ToOrder is { Count: > 0 } items ? shop.FormFor(view.Week, items) : null;

    /// <summary>
    /// The browser sent the form. What was bought there cannot be known, so nothing is ticked. Returns false for a week
    /// that is over and was never planned.
    /// </summary>
    public async Task<bool> MarkSentAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await get.ExecuteAsync(householdId, week, ct) is not { } view) return false;
        // what is in the basket will be bought, so a new menu must not swap the dishes
        if (!view.IsOver) await plans.ChooseDishesAsync(householdId, week, ct);
        return true;
    }
}

internal static class ChoosingDishes
{
    public static async Task ChooseDishesAsync(
        this IWeekPlanRepository plans, Guid householdId, IsoWeek week, CancellationToken ct)
    {
        if (await plans.FindAsync(householdId, week, ct) is { } plan && plan.ChooseAll())
            await plans.SaveAsync(plan, ct);
    }
}
