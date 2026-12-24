using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Shopping;

/// <summary>Sent: what the note got of this week, by the key of the item.</summary>
public sealed record ShoppingListView(
    IsoWeek Week, bool IsOver, ShoppingList List, IReadOnlyDictionary<string, IReadOnlyList<Amount>> Sent)
{
    public IReadOnlyList<NoteLine> NotInNote => List.NotInNote(Sent);
}

/// <summary>Calculated from the plan each time; only the ticks and what went to the note are stored.</summary>
public sealed class GetShoppingList(
    GetWeekPlan plans, IIngredientRepository ingredients, IShoppingTickRepository ticks,
    ISentNoteLineRepository sent)
{
    // until there is a pantry
    private static readonly Dictionary<string, IReadOnlyList<Amount>> NothingAtHome = [];

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<ShoppingListView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await plans.ExecuteAsync(householdId, week, ct) is not { } plan) return null;
        var needed = plan.Dishes.Where(d => !d.IsSkipped).SelectMany(d => d.Recipe.IngredientsFor(d.Servings));
        return new ShoppingListView(week, plan.IsOver, ShoppingList.For(needed, await ingredients.LoadAsync(ct),
            NothingAtHome, await ticks.ListAsync(householdId, week, ct)),
            await sent.ListAsync(householdId, week, ct));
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
            if (ticked == TickState.Bought && !view.IsOver) await plans.ChooseDishesAsync(householdId, week, ct);
            await ticks.SaveAsync(householdId, week, key, tick, ct);
        }
        else
        {
            await ticks.RemoveAsync(householdId, week, key, ct);
        }

        return view with { List = view.List.With(key, state) };
    }
}

/// <summary>Remembers what was handed to the note; whether it arrived there cannot be known.</summary>
public sealed class MarkSentToNote(
    GetShoppingList get, ISentNoteLineRepository sent, IWeekPlanRepository plans)
{
    /// <summary>Lines: the amounts by item key. Null for a week that is over and was never planned.</summary>
    public async Task<ShoppingListView?> ExecuteAsync(Guid householdId, IsoWeek week,
        IReadOnlyDictionary<string, IReadOnlyList<Amount>> lines, CancellationToken ct = default)
    {
        if (await get.ExecuteAsync(householdId, week, ct) is not { } view) return null;
        if (lines.Count == 0) return view;
        // what stands in the note will be bought, so a new menu must not swap the dishes
        if (!view.IsOver) await plans.ChooseDishesAsync(householdId, week, ct);
        var held = lines.ToDictionary(l => l.Key,
            l => ShoppingList.HeldByNote(view.Sent.GetValueOrDefault(l.Key, []), l.Value));
        await sent.SaveAsync(householdId, week, held, ct);
        var all = new Dictionary<string, IReadOnlyList<Amount>>(view.Sent);
        foreach (var (key, amounts) in held) all[key] = amounts;
        return view with { Sent = all };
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
