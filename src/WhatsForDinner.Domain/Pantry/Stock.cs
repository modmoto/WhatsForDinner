using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

/// <summary>What a dish of a week uses of an ingredient. Amount null: to taste.</summary>
public sealed record DishNeed(IsoWeek Week, Ingredient Ingredient, Amount? Amount)
{
    /// <summary>What the catalogue does not know is left out.</summary>
    public static IEnumerable<DishNeed> Of(
        IsoWeek week, IEnumerable<ScaledIngredient> needed, IngredientCatalogue catalogue) =>
        needed.SelectMany(n => (catalogue.ToBuy(n.Name) ?? []).Select(i => new DishNeed(week, i, n.Amount)));
}

/// <summary>
/// What is left of an ingredient at home before the dishes of a week. IsLow: ask whether there is enough. Pack: what to
/// buy when it is empty.
/// </summary>
public sealed record WeekStock(Ingredient Ingredient, Unit Unit, decimal Rest, bool IsEmpty, bool IsLow, Amount? Pack);

/// <summary>
/// Estimates what is left of a pantry item: dishes of weeks that are over took more than their recipes say, planned ones
/// are reserved. Counts by week, so all dishes of the week in which the item was counted use it.
/// </summary>
public sealed class Stock
{
    private const decimal TakenPerNeeded = 1.2m;

    /// <summary>Below this part of the pack it is time to ask.</summary>
    private const decimal LowPart = 0.25m;

    /// <summary>A guess, so that salt and pepper run out one day too.</summary>
    private static readonly Amount ToTaste = new(0.5m, Unit.Teaspoon);

    private readonly List<(IsoWeek Week, decimal Value)> _needed;

    /// <summary>Needs: of all dishes since the item was counted that are not skipped, planned ones included.</summary>
    public Stock(PantryItem item, Ingredient ingredient, IEnumerable<DishNeed> needs)
    {
        (Item, Ingredient) = (item, ingredient);
        _needed =
        [
            .. needs.Where(n => n.Ingredient.Id == ingredient.Id).GroupBy(n => n.Week)
                .Select(w => (w.Key, w.Sum(ValueOf))),
        ];
    }

    public PantryItem Item { get; }
    public Ingredient Ingredient { get; }

    /// <summary>What dishes of that week need, as the recipes say.</summary>
    public decimal NeededIn(IsoWeek week) => _needed.Where(n => n.Week == week).Sum(n => n.Value);

    public decimal RestBefore(IsoWeek week)
    {
        var rest = Item.Counted?.Value ?? 0;
        foreach (var past in UsedWeeksBefore(week))
            rest = Math.Max(rest + AddedIn(past) - NeededIn(past) * TakenPerNeeded, 0);
        return rest + Item.Additions.Where(a => a.Week.WeeksSince(week) >= 0).Sum(a => a.Value);
    }

    public bool WasUsedBefore(IsoWeek week) => UsedWeeksBefore(week).Any(w => NeededIn(w) > 0);

    /// <summary>
    /// The rest does not cover the dishes of that week, or it was used and little is left. What was counted since then
    /// needs no question for being little.
    /// </summary>
    public bool IsLowIn(IsoWeek week) => !Item.IsEmpty && !Item.IsUnknown
        && (RestBefore(week) < NeededIn(week) || (WasUsedBefore(week) && RestBefore(week) < Reserve));

    public WeekStock Before(IsoWeek week) => new(
        Ingredient, Item.Unit, RestBefore(week), Item.IsEmpty, IsLowIn(week), PacksFor(week));

    /// <summary>The usual pack, several if the week needs more. Null: there is no usual pack.</summary>
    public Amount? PacksFor(IsoWeek week) => Pack is { } pack
        ? new(pack * Math.Max(Math.Ceiling(NeededIn(week) / pack), 1), Item.Unit)
        : null;

    /// <summary>
    /// What there must be if the household says it has enough for these weeks, the first one being now: so much that the
    /// question does not come back before the item was used again after them.
    /// </summary>
    public decimal EnoughFor(IReadOnlyList<IsoWeek> weeks)
    {
        var (needed, rest) = (weeks.Sum(NeededIn), RestBefore(weeks[0]));
        if (Reserve > 0) return Math.Max(rest, RoundedUp(needed * TakenPerNeeded + Reserve));
        // nothing known but the recipes: exactly what they say, so that the list asks for nothing more
        var last = weeks.LastOrDefault(w => NeededIn(w) > 0);
        return Math.Max(rest, RoundedUp(needed + (needed - NeededIn(last)) * (TakenPerNeeded - 1)));
    }

    private decimal? Pack => Ingredient.Pack is { } pack ? Ingredient.In(Item.Unit, pack) : null;

    private decimal Reserve => (Pack ?? Item.Counted?.Value ?? 0) * LowPart;

    private decimal AddedIn(IsoWeek week) => Item.Additions.Where(a => a.Week == week).Sum(a => a.Value);

    /// <summary>The oldest first, because a rest cannot go below zero before something is added.</summary>
    private IEnumerable<IsoWeek> UsedWeeksBefore(IsoWeek week) => Item.Since is not { } since
        ? []
        : _needed.Select(n => n.Week).Concat(Item.Additions.Select(a => a.Week)).Distinct()
            .Where(w => w.WeeksSince(since) >= 0 && week.WeeksSince(w) > 0)
            .OrderBy(w => w.WeeksSince(since));

    private decimal ValueOf(DishNeed need) => need.Amount is { } amount ? Ingredient.In(Item.Unit, amount) ?? 0
        : Ingredient.IsStaple ? Ingredient.In(Item.Unit, ToTaste) ?? 0
        : 0;

    private static decimal RoundedUp(decimal value) => Math.Ceiling(value * 100) / 100;
}
