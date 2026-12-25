using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>What the household did with a recipe before the week that is planned.</summary>
public sealed record RecipeHistory
{
    public static readonly RecipeHistory None = new();

    /// <summary>1 to 5 stars. Null: not rated.</summary>
    public int? Rating { get; init; }

    public bool IsFavorite { get; init; }
    public bool IsBlocked { get; init; }
    public IsoWeek? LastCooked { get; init; }
    public IsoWeek? LastProposed { get; init; }
}
