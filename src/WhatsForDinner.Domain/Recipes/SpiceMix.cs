namespace WhatsForDinner.Domain.Recipes;

/// <summary>One part of a spice mix. IngredientId null: the catalogue does not know it.</summary>
public sealed record MixPart(string Name, string? IngredientId);

/// <summary>What an ingredient of a recipe takes of one ingredient at home. Amount null: to taste.</summary>
public sealed record Need(Ingredient Ingredient, Amount? Amount);

/// <summary>What to mix of one part. Amount null: to taste.</summary>
public sealed record MixShare(string Name, string? IngredientId, Amount? Amount);

/// <summary>
/// Splits an amount of a mix into its parts. Nobody publishes the ratios, so each ingredient has a typical share.
/// </summary>
internal static class Mixing
{
    private const decimal UsualDensity = 0.5m;
    private const decimal UsualShare = 1;
    private static readonly Unit Pinch = Unit.Of("Prise");

    public static IReadOnlyList<(MixPart Part, decimal? Milliliters)> Split(
        Ingredient mix, Amount? amount, Func<string, Ingredient?> find)
    {
        var total = mix.Mix.Sum(p => ShareOf(p, find));
        var grams = amount is null ? null : GramsOf(mix, amount);
        return
        [
            .. mix.Mix.Select(p => (p, grams * ShareOf(p, find) / total
                                       / (Find(p, find)?.GramsPerMilliliter ?? UsualDensity))),
        ];
    }

    /// <summary>In quarter teaspoons, below that a pinch.</summary>
    public static Amount? ToMeasure(decimal? milliliters)
    {
        if (milliliters is not { } value) return null;
        var quarters = Math.Round(value / Unit.MillilitersPerTeaspoon * 4, MidpointRounding.AwayFromZero);
        return quarters < 1 ? new(1, Pinch) : new(quarters / 4, Unit.Teaspoon);
    }

    /// <summary>A sachet or piece of a mix weighs as much as its usual pack.</summary>
    private static decimal? GramsOf(Ingredient mix, Amount amount) =>
        mix.In(Unit.Gram, amount)
        ?? (amount.Unit == Unit.Pack || amount.Unit == Unit.Piece ? amount.Value * mix.Pack?.Value : null);

    private static Ingredient? Find(MixPart part, Func<string, Ingredient?> find) =>
        part.IngredientId is { } id ? find(id) : null;

    private static decimal ShareOf(MixPart part, Func<string, Ingredient?> find) =>
        Find(part, find)?.Share ?? UsualShare;
}
