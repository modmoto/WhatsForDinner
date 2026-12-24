using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Shopping;

public enum TickState
{
    Bought,

    /// <summary>Was at home already.</summary>
    HaveIt,
}

/// <summary>What the household did about an item. Amounts: what the list asked for at that time.</summary>
public sealed record Tick(TickState State, IReadOnlyList<Amount> Amounts)
{
    /// <summary>False: the plan needs more now. Of a staple there is a whole pack, so it covers any amount.</summary>
    public bool Covers(ShoppingItem item) =>
        item.IsStaple || item.Amounts.Select(a => a.Converted).All(needed =>
            Amounts.Select(a => a.Converted).Any(a => a.Unit == needed.Unit && a.Value >= needed.Value));
}
