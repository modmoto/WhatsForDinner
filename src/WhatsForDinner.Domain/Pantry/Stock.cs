using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

/// <summary>What a dish of a week uses of an ingredient. Amount null: to taste.</summary>
public sealed record DishNeed(IsoWeek Week, Ingredient Ingredient, Amount? Amount)
{
    /// <summary>What the catalogue does not know is left out.</summary>
    public static IEnumerable<DishNeed> Of(
        IsoWeek week, IEnumerable<ScaledIngredient> needed, IngredientCatalogue catalogue) =>
        needed.SelectMany(n => catalogue.Needed(n) ?? []).Select(n => new DishNeed(week, n.Ingredient, n.Amount));
}

public enum PantryState
{
    Enough,

    /// <summary>Ask whether there is enough.</summary>
    Low,

    /// <summary>The household said so.</summary>
    Empty,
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
                .Select(w => (w.Key, w.Sum(n => ValueOf(n.Amount)))),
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

    /// <summary>The first week is now. Of later weeks only those with a dish that needs the item count.</summary>
    public PantryState StateIn(IReadOnlyList<IsoWeek> weeks) =>
        Item.IsEmpty ? PantryState.Empty
        : weeks.Where((w, i) => i == 0 || NeededIn(w) > 0).Any(IsLowIn) ? PantryState.Low
        : PantryState.Enough;

    /// <summary>False: exactly what the household counted.</summary>
    public bool IsEstimateIn(IsoWeek week) =>
        Item.Additions.Count > 0 || Item.Counted is { IsGuess: true } || WasUsedBefore(week);

    /// <summary>A value of this item to be read: from 1000 on in kg or l, an estimate not more exact than it is.</summary>
    public Amount? Readable(decimal value, bool isEstimate)
    {
        var isWeight = Item.Unit == Unit.Gram || Item.Unit == Unit.Milliliter;
        var step = !isWeight ? 0.5m : value >= 1000 ? 100 : value >= 100 ? 10 : 1;
        var rounded = isEstimate ? Math.Round(value / step, MidpointRounding.AwayFromZero) * step : value;
        if (rounded <= 0) return null;
        if (!isWeight || rounded < 1000) return new(rounded, Item.Unit);
        return new(rounded / 1000, Item.Unit == Unit.Gram ? Unit.Kilogram : Unit.Liter);
    }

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
        var needed = weeks.Sum(NeededIn);
        // nothing known but the recipes: exactly what they say, so that the list asks for nothing more
        var last = weeks.LastOrDefault(w => NeededIn(w) > 0);
        var enough = WithReserve(needed) ?? needed + (needed - NeededIn(last)) * (TakenPerNeeded - 1);
        return Math.Max(RestBefore(weeks[0]), RoundedUp(enough));
    }

    /// <summary>The same if a dish needs this much that may not be planned. Amount null: to taste.</summary>
    public decimal EnoughFor(IReadOnlyList<IsoWeek> weeks, Amount? amount)
    {
        var needed = ValueOf(amount);
        return Math.Max(EnoughFor(weeks), RoundedUp(WithReserve(needed) ?? needed));
    }

    /// <summary>What there is if the household says it has the item: a full pack, unless some of it was known to be there.</summary>
    public decimal AtHome(IsoWeek now, decimal enough) => RestBefore(now) > 0 ? enough : Math.Max(enough, Pack ?? 0);

    /// <summary>
    /// What leaves the reserve when the dishes have taken their part. Without a usual pack the reserve is a part of the
    /// result itself. Null: there is neither a pack nor a count to tell what is little.
    /// </summary>
    private decimal? WithReserve(decimal needed) =>
        Pack is { } pack ? needed * TakenPerNeeded + pack * LowPart
        : Item.Counted is { Value: > 0 } counted
            ? Math.Max(needed * TakenPerNeeded / (1 - LowPart), counted.Value * LowPart)
            : null;

    private decimal? Pack => Ingredient.Pack is { } pack ? Ingredient.In(Item.Unit, pack) : null;

    private decimal Reserve => (Pack ?? Item.Counted?.Value ?? 0) * LowPart;

    private decimal AddedIn(IsoWeek week) => Item.Additions.Where(a => a.Week == week).Sum(a => a.Value);

    /// <summary>The oldest first, because a rest cannot go below zero before something is added.</summary>
    private IEnumerable<IsoWeek> UsedWeeksBefore(IsoWeek week) => Item.Since is not { } since
        ? []
        : _needed.Select(n => n.Week).Concat(Item.Additions.Select(a => a.Week)).Distinct()
            .Where(w => w.WeeksSince(since) >= 0 && week.WeeksSince(w) > 0)
            .OrderBy(w => w.WeeksSince(since));

    private decimal ValueOf(Amount? needed) => needed is { } amount ? Ingredient.In(Item.Unit, amount) ?? 0
        : Ingredient.IsStaple ? Ingredient.In(Item.Unit, ToTaste) ?? 0
        : 0;

    private static decimal RoundedUp(decimal value) => Math.Ceiling(value * 100) / 100;
}
