using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>An ingredient as the recipe names it, with the amounts the source gives per number of servings.</summary>
public sealed class RecipeIngredient
{
    private readonly SortedDictionary<int, Amount> _amounts;

    public RecipeIngredient(string? name, IReadOnlyDictionary<int, Amount> amounts, string? picture = null)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.IngredientNameMissing);
        if (amounts.Keys.Any(servings => servings < 1)) throw new DomainException(DomainError.ServingsOutOfRange);
        Picture = picture;
        (Name, _amounts) = (trimmed, new SortedDictionary<int, Amount>(amounts.ToDictionary()));
    }

    public string Name { get; }

    /// <summary>File name in the recipe's folder.</summary>
    public string? Picture { get; }

    /// <summary>Unchanged from the source, by servings. Empty: to taste.</summary>
    public IReadOnlyDictionary<int, Amount> Amounts => _amounts;

    /// <summary>
    /// The source's own amount if it has one, because it is rounded to packs. Otherwise calculated from the
    /// neighbouring servings. Null: to taste.
    /// </summary>
    public Amount? For(int servings)
    {
        if (servings < 1) throw new DomainException(DomainError.ServingsOutOfRange);
        if (_amounts.Count == 0) return null;

        var usable = _amounts.Where(a => !IsMistake(a.Value)).ToList();
        if (usable.Exists(a => a.Key == servings)) return _amounts[servings];

        var fewer = usable.FindLastIndex(a => a.Key < servings);
        if (fewer < 0) return Proportional(usable[0], servings);
        if (fewer == usable.Count - 1) return Proportional(usable[fewer], servings);
        return Between(usable[fewer], usable[fewer + 1], servings);
    }

    /// <summary>HelloFresh has recipes with 2, 450 and 4 pieces for 2, 3 and 4 servings.</summary>
    private bool IsMistake(Amount amount)
    {
        var (fewest, most) = (_amounts.First().Value, _amounts.Last().Value);
        return amount.Unit == fewest.Unit && amount.Unit == most.Unit
            && (amount.Value < Math.Min(fewest.Value, most.Value) || amount.Value > Math.Max(fewest.Value, most.Value));
    }

    private static Amount Proportional(KeyValuePair<int, Amount> from, int servings) =>
        new(from.Value.Value * servings / from.Key, from.Value.Unit);

    private static Amount Between(KeyValuePair<int, Amount> fewer, KeyValuePair<int, Amount> more, int servings) =>
        fewer.Value.Unit == more.Value.Unit
            ? new(fewer.Value.Value
                + (more.Value.Value - fewer.Value.Value) * (servings - fewer.Key) / (more.Key - fewer.Key),
                fewer.Value.Unit)
            : Proportional(fewer, servings);
}

/// <summary>Value per serving.</summary>
public sealed record Nutrient(string Name, decimal Amount, string Unit);

/// <summary>An ingredient for a chosen number of servings. No amount: to taste.</summary>
public sealed record ScaledIngredient(string Name, Amount? Amount);
