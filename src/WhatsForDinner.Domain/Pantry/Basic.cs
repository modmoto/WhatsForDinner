using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

public enum BasicState
{
    Missing,
    Low,
    AtHome,
}

/// <summary>A basic of the catalogue for one household. IsKnown: the pantry knows something about it.</summary>
public sealed record Basic(Ingredient Ingredient, BasicState State, bool IsWanted, bool IsKnown)
{
    public bool IsToBuy => IsWanted && State != BasicState.AtHome;

    /// <summary>It was there once and runs out.</summary>
    public bool IsToRefill => IsToBuy && IsKnown;

    /// <summary>All of them, in the order one walks through the shop.</summary>
    public static IReadOnlyList<Basic> Of(HouseholdPantry pantry, IReadOnlySet<string> unwanted) =>
    [
        .. pantry.Catalogue.All.Where(i => i.IsBasic)
            .OrderBy(i => i.Aisle).ThenBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase)
            .Select(i => new Basic(i, StateOf(pantry.Find(i.Id), pantry.OpenWeeks), !unwanted.Contains(i.Id),
                pantry.Find(i.Id) is not null)),
    ];

    private static BasicState StateOf(Stock? stock, IReadOnlyList<IsoWeek> weeks) =>
        stock is null || stock.Item.IsEmpty || stock.RestBefore(weeks[0]) <= 0 ? BasicState.Missing
        : stock.StateIn(weeks) == PantryState.Low ? BasicState.Low
        : BasicState.AtHome;
}
