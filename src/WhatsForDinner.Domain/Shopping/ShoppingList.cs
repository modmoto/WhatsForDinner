using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Shopping;

/// <summary>
/// Key: the same item keeps it when the plan changes. Aisle null: the catalogue does not know the ingredient, Name is
/// the one of the recipe. Amounts: side by side if their units do not convert, none if only used to taste.
/// Tick null: open.
/// </summary>
public sealed record ShoppingItem(
    string Key, string Name, Aisle? Aisle, bool IsStaple, IReadOnlyList<Amount> Amounts, bool IsUsedToTaste,
    TickState? Tick = null);

/// <summary>
/// An open item with what the note does not hold of it yet. IsMore: the note has a line of it already, the amounts are
/// the difference.
/// </summary>
public sealed record NoteLine(ShoppingItem Item, bool IsMore);

/// <summary>What the dishes of a week need, each ingredient once, in the order one walks through the shop.</summary>
public sealed record ShoppingList(IReadOnlyList<ShoppingItem> Items)
{
    // nobody buys another onion for a twentieth of one; also swallows the noise of fractions
    private const decimal Tolerance = 0.05m;

    /// <summary>AtHome: amounts of the pantry by ingredient id. Ticks: by the key of the item.</summary>
    public static ShoppingList For(IEnumerable<ScaledIngredient> needed, IngredientCatalogue catalogue,
        IReadOnlyDictionary<string, IReadOnlyList<Amount>> atHome, IReadOnlyDictionary<string, Tick> ticks) => new(
    [
        .. needed.SelectMany(n => ItemsFor(n, catalogue))
            .Where(i => i.Aisle != Aisle.NotBought)
            .GroupBy(i => i.Key)
            .Select(same => Merged([.. same], atHome.GetValueOrDefault(same.Key, [])))
            .OfType<ShoppingItem>()
            .Select(i => ticks.TryGetValue(i.Key, out var tick) && tick.Covers(i) ? i with { Tick = tick.State } : i)
            .OrderBy(i => i.Aisle is null).ThenBy(i => i.Aisle)
            .ThenBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase),
    ]);

    /// <summary>
    /// What is still to be appended to the note. Sent: the amounts it got so far, by the key of the item. The note is
    /// only appended to, so an amount that shrank or an item that left the list changes nothing.
    /// </summary>
    public IReadOnlyList<NoteLine> NotInNote(IReadOnlyDictionary<string, IReadOnlyList<Amount>> sent)
    {
        List<NoteLine> lines = [];
        foreach (var item in Items.Where(i => i.Tick is null))
        {
            if (!sent.TryGetValue(item.Key, out var before))
            {
                lines.Add(new(item, false));
                continue;
            }

            List<Amount> more = [.. item.Amounts.Select(a => Beyond(a, before)).OfType<Amount>()];
            if (more.Count > 0) lines.Add(new(item with { Amounts = more }, true));
        }

        return lines;
    }

    /// <summary>What to order in a shop: the open items without the staples, which are probably at home.</summary>
    public IReadOnlyList<ShoppingItem> ToOrder => [.. Items.Where(i => i.Tick is null && !i.IsStaple)];

    /// <summary>What the note holds of an item after it got these amounts: per unit the most it ever got.</summary>
    public static IReadOnlyList<Amount> HeldByNote(IEnumerable<Amount> before, IEnumerable<Amount> sent) =>
    [
        .. before.Concat(sent).Select(a => a.Converted).GroupBy(a => a.Unit)
            .Select(g => new Amount(g.Max(a => a.Value), g.Key)),
    ];

    /// <summary>What to remember for an item ticked now.</summary>
    public Tick TickFor(string key, TickState state) =>
        new(state, (Items.FirstOrDefault(i => i.Key == key)
            ?? throw new DomainException(DomainError.ItemNotOnList)).Amounts);

    /// <summary>State null: open again.</summary>
    public ShoppingList With(string key, TickState? state) =>
        new([.. Items.Select(i => i.Key == key ? i with { Tick = state } : i)]);

    /// <summary>
    /// Several for "A/B". The source gives one amount for all of them, so each gets it in full: rather too much than
    /// too little.
    /// </summary>
    private static IEnumerable<ShoppingItem> ItemsFor(ScaledIngredient needed, IngredientCatalogue catalogue)
    {
        IReadOnlyList<Amount> amounts = needed.Amount is { } amount ? [amount] : [];
        var match = catalogue.Match(needed.Name);
        return match.IsComplete
            ? match.Ingredients.Select(catalogue.ToBuy).Distinct()
                .Select(i => new ShoppingItem(i.Id, i.Name, i.Aisle, i.IsStaple, amounts, needed.Amount is null))
            // the colon keeps it apart from the ids of the catalogue
            : [new($"name:{IngredientCatalogue.KeyOf(needed.Name)}", needed.Name, null, false, amounts,
                needed.Amount is null)];
    }

    /// <summary>Null: there is enough at home.</summary>
    private static ShoppingItem? Merged(IReadOnlyList<ShoppingItem> same, IReadOnlyList<Amount> atHome)
    {
        List<Amount> amounts = [.. same.SelectMany(i => i.Amounts)];
        var onlySpoons = amounts.All(a => a.Unit != Unit.Milliliter);
        List<Amount> missing =
        [
            .. amounts.Select(a => a.Converted).GroupBy(a => a.Unit)
                .Select(g => (Unit: g.Key, Value: g.Sum(a => a.Value)
                    - atHome.Select(a => a.Converted).Where(a => a.Unit == g.Key).Sum(a => a.Value)))
                .Where(m => m.Value > 0)
                .OrderBy(m => m.Unit == Unit.Gram || m.Unit == Unit.Milliliter)
                .ThenBy(m => m.Unit.Code, StringComparer.Ordinal)
                .Select(m => m.Unit == Unit.Milliliter && onlySpoons ? InSpoons(m.Value) : ToBuy(m.Value, m.Unit)),
        ];
        return missing.Count == 0 && atHome.Count > 0
            ? null
            : same[0] with { Amounts = missing, IsUsedToTaste = same.Any(i => i.IsUsedToTaste) };
    }

    /// <summary>Null: the note has that much already.</summary>
    private static Amount? Beyond(Amount needed, IReadOnlyList<Amount> before)
    {
        var converted = needed.Converted;
        var value = converted.Value
            - before.Select(a => a.Converted).Where(a => a.Unit == converted.Unit).Sum(a => a.Value);
        if (value <= 0) return null;
        return needed.Unit == converted.Unit ? new(value, needed.Unit) : InSpoons(value);
    }

    /// <summary>A unit we do not know may be divisible, so its amount stays as it is.</summary>
    private static Amount ToBuy(decimal value, Unit unit) => new(unit.IsKnown ? RoundedUp(value) : value, unit);

    /// <summary>Half tablespoons, below one tablespoon whole teaspoons.</summary>
    private static Amount InSpoons(decimal milliliters) => milliliters < Unit.MillilitersPerTablespoon
        ? new(RoundedUp(milliliters / Unit.MillilitersPerTeaspoon), Unit.Teaspoon)
        : new(RoundedUp(milliliters / Unit.MillilitersPerTablespoon * 2) / 2, Unit.Tablespoon);

    private static decimal RoundedUp(decimal value) => Math.Max(Math.Ceiling(value - Tolerance), 1);
}
