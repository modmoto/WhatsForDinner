using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Shopping;

/// <summary>
/// Key: the same item keeps it when the plan changes. Aisle null: the catalogue does not know the ingredient, Name is
/// the one of the recipe. Amounts: side by side if their units do not convert, none if only used to taste.
/// Tick null: open. IsStockUp: a staple the household called empty; the amounts are packs to buy, not what the dishes
/// need. IsLow: a staple of the pantry that may not be enough.
/// </summary>
public sealed record ShoppingItem(
    string Key, string Name, Aisle? Aisle, bool IsStaple, IReadOnlyList<Amount> Amounts, bool IsUsedToTaste,
    TickState? Tick = null, bool IsStockUp = false, bool IsLow = false)
{
    /// <summary>To be checked at home, not to be bought right away.</summary>
    public bool IsProbablyAtHome => IsStaple && !IsStockUp;
}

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

    /// <summary>
    /// Pantry: what is there before the dishes of the week, by ingredient id. Ticks: by the key of the item.
    /// </summary>
    public static ShoppingList For(IEnumerable<ScaledIngredient> needed, IngredientCatalogue catalogue,
        IReadOnlyDictionary<string, WeekStock> pantry, IReadOnlyDictionary<string, Tick> ticks) => new(
    [
        .. needed.SelectMany(n => ItemsFor(n, catalogue))
            .Where(i => i.Aisle != Aisle.NotBought)
            .GroupBy(i => i.Key)
            .Select(same => ItemFor([.. same], pantry.GetValueOrDefault(same.Key), ticks.GetValueOrDefault(same.Key)))
            .OfType<ShoppingItem>()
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
            if (more.Count == 0) continue;
            // the note has what the dishes need of it, packs to buy are no addition to that
            lines.Add(item.IsStockUp ? new(item, false) : new(item with { Amounts = more }, true));
        }

        return lines;
    }

    /// <summary>What to order in a shop: the open items without the staples that are probably at home.</summary>
    public IReadOnlyList<ShoppingItem> ToOrder => [.. Items.Where(i => i.Tick is null && !i.IsProbablyAtHome)];

    /// <summary>What the note holds of an item after it got these amounts: per unit the most it ever got.</summary>
    public static IReadOnlyList<Amount> HeldByNote(IEnumerable<Amount> before, IEnumerable<Amount> sent) =>
    [
        .. before.Concat(sent).Select(a => a.Converted).GroupBy(a => a.Unit)
            .Select(g => new Amount(g.Max(a => a.Value), g.Key)),
    ];

    /// <summary>What to remember for an item ticked now.</summary>
    public Tick TickFor(string key, TickState state)
    {
        var item = Items.FirstOrDefault(i => i.Key == key) ?? throw new DomainException(DomainError.ItemNotOnList);
        return new(state, item.Amounts, item.IsStockUp);
    }

    /// <summary>
    /// Several for "A/B". The source gives one amount for all of them, so each gets it in full: rather too much than
    /// too little.
    /// </summary>
    private static IEnumerable<ShoppingItem> ItemsFor(ScaledIngredient needed, IngredientCatalogue catalogue)
    {
        IReadOnlyList<Amount> amounts = needed.Amount is { } amount ? [amount] : [];
        return catalogue.ToBuy(needed.Name) is { } known
            ? known.Select(i =>
                new ShoppingItem(i.Id, i.Name, i.Aisle, i.IsStaple, amounts, needed.Amount is null))
            // the colon keeps it apart from the ids of the catalogue
            : [new($"name:{IngredientCatalogue.KeyOf(needed.Name)}", needed.Name, null, false, amounts,
                needed.Amount is null)];
    }

    /// <summary>Null: there is enough at home.</summary>
    private static ShoppingItem? ItemFor(IReadOnlyList<ShoppingItem> same, WeekStock? stock, Tick? tick)
    {
        List<Amount> amounts = [.. same.SelectMany(i => i.Amounts)];
        var onlySpoons = amounts.All(a => a.Unit != Unit.Milliliter && a.Unit != Unit.Liter);
        List<Amount> sums =
            [.. amounts.Select(a => a.Converted).GroupBy(a => a.Unit).Select(g => new Amount(g.Sum(a => a.Value), g.Key))];
        var item = same[0] with { Amounts = ToBuy(sums, onlySpoons), IsUsedToTaste = same.Any(i => i.IsUsedToTaste) };
        if (item.IsStaple) return StapleFor(item, stock, tick);

        if (stock is { Rest: > 0 })
        {
            var missing = Missing(sums, stock);
            if (missing.Count == 0) return null;
            item = item with { Amounts = ToBuy(missing, onlySpoons) };
        }

        return tick?.Covers(item) == true ? item with { Tick = tick.State } : item;
    }

    private static ShoppingItem? StapleFor(ShoppingItem needed, WeekStock? stock, Tick? tick)
    {
        // a tick puts it into the pantry, so it holds until the household says that it is empty
        if (tick is not null && stock is not { IsEmpty: true })
            return needed with
            {
                Tick = tick.State, IsStockUp = tick.IsStockUp, Amounts = tick.IsStockUp ? tick.Amounts : needed.Amounts,
            };
        return stock switch
        {
            null => needed,
            { IsEmpty: true } => needed with
            {
                IsStockUp = true, Amounts = stock.Pack is { } pack ? [pack] : needed.Amounts,
            },
            { IsLow: true } => needed with { IsLow = true },
            _ => null,
        };
    }

    private static List<Amount> Missing(IEnumerable<Amount> needed, WeekStock stock)
    {
        List<Amount> missing = [];
        var rest = stock.Rest;
        foreach (var amount in needed)
        {
            var atHome = rest > 0 ? stock.Ingredient.In(amount.Unit, new Amount(rest, stock.Unit)) ?? 0 : 0;
            if (atHome < amount.Value - Tolerance) missing.Add(new Amount(amount.Value - atHome, amount.Unit));
            if (atHome > 0) rest -= rest * Math.Min(amount.Value / atHome, 1);
        }

        return missing;
    }

    private static List<Amount> ToBuy(IEnumerable<Amount> sums, bool onlySpoons) =>
    [
        .. sums.OrderBy(a => a.Unit == Unit.Gram || a.Unit == Unit.Milliliter)
            .ThenBy(a => a.Unit.Code, StringComparer.Ordinal)
            .Select(a => a.Unit == Unit.Milliliter && onlySpoons ? InSpoons(a.Value) : ToBuy(a.Value, a.Unit)),
    ];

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
