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

/// <summary>What the dishes of a week need, each ingredient once, in the order one walks through the shop.</summary>
public sealed record ShoppingList(IReadOnlyList<ShoppingItem> Items)
{
    // nobody buys another onion for a twentieth of one; also swallows the noise of fractions
    private const decimal Tolerance = 0.05m;

    /// <summary>
    /// Pantry: what is there before the dishes of the week, by ingredient id. Ticks: by the key of the item.
    /// </summary>
    public static ShoppingList For(IEnumerable<ScaledIngredient> needed, IngredientCatalogue catalogue,
        IReadOnlyDictionary<string, WeekStock> pantry, IReadOnlyDictionary<string, Tick> ticks)
    {
        var items = needed.SelectMany(n => ItemsFor(n, catalogue))
            .Where(i => i.Aisle != Aisle.NotBought)
            .GroupBy(i => i.Key)
            .Select(same => ItemFor([.. same], pantry.GetValueOrDefault(same.Key), TickOff(ticks, same.Key),
                catalogue.Find(same.Key)))
            .OfType<ShoppingItem>()
            .ToDictionary(i => i.Key);
        // what was put onto the list for the pantry stays on it, whether a dish needs it or not
        foreach (var (key, tick) in ticks)
        {
            if (!tick.IsStockUp || catalogue.Find(key) is not { } ingredient) continue;
            var isAdded = tick.State == TickState.Added;
            if (items.TryGetValue(key, out var item) && !(isAdded && item.IsProbablyAtHome)) continue;
            items[key] = new ShoppingItem(key, ingredient.Name, ingredient.Aisle, ingredient.IsStaple, tick.Amounts,
                IsUsedToTaste: false, isAdded ? null : tick.State, IsStockUp: true);
        }

        return new(
        [
            .. items.Values.OrderBy(i => i.Aisle is null).ThenBy(i => i.Aisle)
                .ThenBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase),
        ]);
    }

    private static Tick? TickOff(IReadOnlyDictionary<string, Tick> ticks, string key) =>
        ticks.GetValueOrDefault(key) is { State: not TickState.Added } tick ? tick : null;

    /// <summary>What to order in a shop: the open items without the staples that are probably at home.</summary>
    public IReadOnlyList<ShoppingItem> ToOrder => [.. Items.Where(i => i.Tick is null && !i.IsProbablyAtHome)];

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
        return catalogue.Needed(needed) is { } known
            ? known.Select(n => new ShoppingItem(n.Ingredient.Id, n.Ingredient.Name, n.Ingredient.Aisle,
                n.Ingredient.IsStaple, AmountsOf(n.Amount), n.Amount is null))
            // the colon keeps it apart from the ids of the catalogue
            : [new($"name:{IngredientCatalogue.KeyOf(needed.Name)}", needed.Name, null, false,
                AmountsOf(needed.Amount), needed.Amount is null)];
    }

    private static IReadOnlyList<Amount> AmountsOf(Amount? amount) => amount is null ? [] : [amount];

    /// <summary>Null: there is enough at home.</summary>
    private static ShoppingItem? ItemFor(IReadOnlyList<ShoppingItem> same, WeekStock? stock, Tick? tick,
        Ingredient? ingredient)
    {
        List<Amount> amounts = [.. same.SelectMany(i => i.Amounts)];
        var onlySpoons = amounts.All(a => a.Unit != Unit.Milliliter && a.Unit != Unit.Liter);
        List<Amount> sums =
            [.. InBuyingUnit(amounts, ingredient).GroupBy(a => a.Unit).Select(g => new Amount(g.Sum(a => a.Value), g.Key))];
        var item = same[0] with { Amounts = ToBuy(sums, onlySpoons), IsUsedToTaste = same.Any(i => i.IsUsedToTaste) };
        if (item.IsStaple) return StapleFor(item, stock, tick, ingredient is { IsRare: true } ? ingredient : null);

        if (stock is { Rest: > 0 })
        {
            var missing = Missing(sums, stock);
            // buying a basic fills the pantry, which then covers it: it stays on the list as ticked
            if (missing.Count == 0)
                return stock.Ingredient.IsBasic && tick is not null
                    ? item with { Amounts = tick.Amounts, Tick = tick.State, IsStockUp = tick.IsStockUp }
                    : null;
            item = item with { Amounts = ToBuy(missing, onlySpoons) };
        }

        return tick?.Covers(item) == true ? item with { Tick = tick.State } : item;
    }

    /// <summary>
    /// In the unit of the pack where it converts: pieces and weight always, ml and g only if both occur, so that spoons
    /// stay spoons.
    /// </summary>
    private static IEnumerable<Amount> InBuyingUnit(IReadOnlyList<Amount> amounts, Ingredient? ingredient)
    {
        List<Amount> converted = [.. amounts.Select(a => a.Converted)];
        if (ingredient?.Pack is not { Unit: var unit }) return converted;
        var isMixed = converted.Select(a => a.Unit).Distinct().Count() > 1;
        return converted.Select(a =>
            (isMixed || unit == Unit.Piece || a.Unit == Unit.Piece || a.Unit == Unit.Pack)
            && ingredient.In(unit, a) is { } value
                ? new Amount(value, unit)
                : a);
    }

    private static ShoppingItem? StapleFor(ShoppingItem needed, WeekStock? stock, Tick? tick, Ingredient? rare)
    {
        // a tick puts it into the pantry, so it holds until the household says that it is empty
        if (tick is not null && stock is not { IsEmpty: true })
            return needed with
            {
                Tick = tick.State, IsStockUp = tick.IsStockUp, Amounts = tick.IsStockUp ? tick.Amounts : needed.Amounts,
            };
        return stock switch
        {
            null when rare?.Pack is { } pack => needed with { IsStockUp = true, Amounts = [pack] },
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

    /// <summary>A unit we do not know may be divisible, so its amount stays as it is.</summary>
    private static Amount ToBuy(decimal value, Unit unit) => new(unit.IsKnown ? RoundedUp(value) : value, unit);

    /// <summary>Half tablespoons, below one tablespoon whole teaspoons.</summary>
    private static Amount InSpoons(decimal milliliters) => milliliters < Unit.MillilitersPerTablespoon
        ? new(RoundedUp(milliliters / Unit.MillilitersPerTeaspoon), Unit.Teaspoon)
        : new(RoundedUp(milliliters / Unit.MillilitersPerTablespoon * 2) / 2, Unit.Tablespoon);

    private static decimal RoundedUp(decimal value) => Math.Max(Math.Ceiling(value - Tolerance), 1);
}
