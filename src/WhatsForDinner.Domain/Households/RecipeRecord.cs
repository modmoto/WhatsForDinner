using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Households;

/// <summary>A dish of a week that is over: cooked unless skipped.</summary>
public sealed record PastDish(IsoWeek Week, bool IsSkipped);

/// <summary>What a card says about a recipe.</summary>
public enum RecipeBadge
{
    New,
}

/// <summary>What a household thinks of a recipe and did with it.</summary>
public sealed record RecipeRecord(Guid HouseholdId, Guid RecipeId)
{
    public const int MaxRating = 5;

    private readonly int? _rating;

    /// <summary>1 to 5 stars. Null: not rated.</summary>
    public int? Rating
    {
        get => _rating;
        init => _rating = value is null or (>= 1 and <= MaxRating)
            ? value
            : throw new DomainException(DomainError.RatingOutOfRange);
    }

    public bool IsFavorite { get; init; }

    /// <summary>Never proposed again, but still to be found and planned by hand.</summary>
    public bool IsBlocked { get; init; }

    /// <summary>A favorite is not blocked.</summary>
    public RecipeRecord WithFavorite(bool isFavorite) =>
        this with { IsFavorite = isFavorite, IsBlocked = IsBlocked && !isFavorite };

    /// <summary>A blocked recipe is no favorite.</summary>
    public RecipeRecord WithBlocked(bool isBlocked) =>
        this with { IsBlocked = isBlocked, IsFavorite = IsFavorite && !isBlocked };

    /// <summary>The latest first. Not stored: it follows from the week plans.</summary>
    public IReadOnlyList<PastDish> Past { get; init; } = [];

    public int TimesCooked => Past.Count(p => !p.IsSkipped);

    public IsoWeek? LastCooked => Past.FirstOrDefault(p => !p.IsSkipped)?.Week;

    /// <summary>None for a rated recipe, its stars say more. New: the source calls it new and the household never cooked it.</summary>
    public RecipeBadge? Badge(bool isNewInMenu) =>
        isNewInMenu && Rating is null && TimesCooked == 0 ? RecipeBadge.New : null;

    /// <summary>By recipe id, from what is stored and the plans of the weeks that are over.</summary>
    public static IReadOnlyDictionary<Guid, RecipeRecord> Of(
        Guid householdId, IEnumerable<RecipeRecord> stored, IEnumerable<WeekPlan> over)
    {
        var records = stored.ToDictionary(r => r.RecipeId);
        foreach (var plan in over.OrderByDescending(p => p.Week.Year).ThenByDescending(p => p.Week.Week))
        {
            foreach (var dish in plan.Dishes)
            {
                var record = records.GetValueOrDefault(dish.RecipeId) ?? new RecipeRecord(householdId, dish.RecipeId);
                records[dish.RecipeId] = record with { Past = [.. record.Past, new PastDish(plan.Week, dish.IsSkipped)] };
            }
        }

        return records;
    }
}
