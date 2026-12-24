using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Shopping;

public enum TickState
{
    Bought,

    /// <summary>Was at home already.</summary>
    HaveIt,
}

/// <summary>
/// What the household did about an item. Amounts: what the list asked for at that time. IsStockUp: it asked for packs of
/// an empty staple.
/// </summary>
public sealed record Tick(TickState State, IReadOnlyList<Amount> Amounts, bool IsStockUp = false)
{
    /// <summary>False: the plan needs more now.</summary>
    public bool Covers(ShoppingItem item) =>
        item.Amounts.Select(a => a.Converted).All(needed =>
            Amounts.Select(a => a.Converted).Any(a => a.Unit == needed.Unit && a.Value >= needed.Value));
}
