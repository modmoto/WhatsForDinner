using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Shopping;

public enum TickState
{
    Bought,

    /// <summary>Was at home already.</summary>
    HaveIt,

    /// <summary>Not ticked off: a basic the household put onto the list itself.</summary>
    Added,
}

/// <summary>
/// What the household did about an item. Amounts: what the list asked for at that time. IsStockUp: it asked for packs for
/// the pantry, not for what the dishes need.
/// </summary>
public sealed record Tick(TickState State, IReadOnlyList<Amount> Amounts, bool IsStockUp = false)
{
    /// <summary>False: the plan needs more now.</summary>
    public bool Covers(ShoppingItem item) =>
        item.Amounts.Select(a => a.Converted).All(needed =>
            Amounts.Select(a => a.Converted).Any(a => a.Unit == needed.Unit && a.Value >= needed.Value));
}
