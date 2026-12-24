using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

/// <summary>What the household had at that time, zero if it was empty. IsGuess: it only said that there is enough.</summary>
public sealed record PantryCount(decimal Value, DateTimeOffset At, bool IsGuess = false);

/// <summary>Added in Week by a tick on the shopping list of List, which can be taken back.</summary>
public sealed record PantryAddition(IsoWeek List, IsoWeek Week, decimal Value);

/// <summary>
/// What the household said about an ingredient at home. What dishes used since is not stored: it follows from the week
/// plans (see <see cref="Stock"/>), so a dish marked as skipped later corrects it.
/// </summary>
public sealed class PantryItem
{
    /// <summary>What a household can count in.</summary>
    public static readonly IReadOnlyList<Unit> Units =
        [Unit.Gram, Unit.Kilogram, Unit.Milliliter, Unit.Liter, Unit.Piece, Unit.Pack];

    /// <summary>In g, ml or whatever else is counted; more is a typing mistake.</summary>
    public const decimal MaxAmount = 100_000;

    private PantryItem(Guid householdId, string ingredientId, Unit unit) =>
        (HouseholdId, IngredientId, Unit) = (householdId, ingredientId, unit);

    public Guid HouseholdId { get; }
    public string IngredientId { get; }

    /// <summary>Of the count and all additions.</summary>
    public Unit Unit { get; private set; }

    /// <summary>Null: never counted, there are only additions.</summary>
    public PantryCount? Counted { get; private set; }

    /// <summary>Since it was counted.</summary>
    public IReadOnlyList<PantryAddition> Additions { get; private set; } = [];

    /// <summary>The household said so. What is only estimated to be used up is not empty.</summary>
    public bool IsEmpty => Counted is { Value: 0 } && Additions.Count == 0;

    /// <summary>Nothing is known any more, so there is nothing to store.</summary>
    public bool IsUnknown => Counted is null && Additions.Count == 0;

    /// <summary>The first week whose dishes use what is there. Null: nothing is known.</summary>
    public IsoWeek? Since => Counted is { } counted ? IsoWeek.Of(counted.At)
        : Additions.Count == 0 ? null
        : Additions.Select(a => a.Week).MinBy(w => (w.Year, w.Week));

    /// <summary>Nothing said yet. Unit: only used without a usual pack.</summary>
    public static PantryItem New(Guid householdId, Ingredient ingredient, Unit unit)
    {
        if (ingredient.Aisle == Aisle.NotBought) throw new DomainException(DomainError.NotForPantry);
        return new(householdId, ingredient.Id, ingredient.Pack?.Unit ?? unit);
    }

    /// <summary>For the persistence adapter.</summary>
    public static PantryItem Restore(Guid householdId, string ingredientId, Unit unit, PantryCount? counted,
        IReadOnlyList<PantryAddition> additions) =>
        new(householdId, ingredientId, unit) { Counted = counted, Additions = additions };

    /// <summary>
    /// Replaces all that was known. "2 pieces" or "2 packs" of something sold by weight are two usual packs.
    /// </summary>
    public void Count(Amount amount, Ingredient ingredient, DateTimeOffset now)
    {
        if (!amount.Unit.IsKnown) throw new DomainException(DomainError.UnitDoesNotFit);
        if (amount.Value > MaxAmount) throw new DomainException(DomainError.AmountTooLarge);
        var converted = InUnitOfPack(amount, ingredient);
        if (converted.Value > MaxAmount) throw new DomainException(DomainError.AmountTooLarge);
        Unit = converted.Unit;
        Set(new PantryCount(converted.Value, now));
    }

    /// <summary>There is still this much or more; the household did not measure it.</summary>
    public void Confirm(decimal enough, DateTimeOffset now) => Set(new PantryCount(enough, now, IsGuess: true));

    /// <summary>A staple or basic is remembered as empty, so that it is bought again; anything else is forgotten.</summary>
    public void MarkEmpty(Ingredient ingredient, DateTimeOffset now) =>
        Set(ingredient.IsStaple || ingredient.IsBasic ? new PantryCount(0, now) : null);

    /// <summary>Replaces what a tick on the same list added before.</summary>
    public void Add(IsoWeek list, decimal value, DateTimeOffset now)
    {
        TakeBack(list);
        if (value > 0) Additions = [.. Additions, new PantryAddition(list, IsoWeek.Of(now), value)];
    }

    /// <summary>Does nothing if it was counted after that.</summary>
    public void TakeBack(IsoWeek list) => Additions = [.. Additions.Where(a => a.List != list)];

    private void Set(PantryCount? count) => (Counted, Additions) = (count, []);

    private static Amount InUnitOfPack(Amount amount, Ingredient ingredient)
    {
        if (ingredient.Pack is not { } pack) return amount.Converted;
        if (ingredient.In(pack.Unit, amount) is { } value) return new(value, pack.Unit);
        return amount.Unit == Unit.Piece || amount.Unit == Unit.Pack
            ? new(amount.Value * pack.Value, pack.Unit)
            : throw new DomainException(DomainError.UnitDoesNotFit);
    }
}
