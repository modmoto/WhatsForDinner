using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

public enum Diet
{
    Vegetarian,
    Vegan,
}

/// <summary>
/// What the source says about a dish; a sync replaces it as a whole. Only the name is mandatory, because
/// HelloFresh also has recipes without ingredients or steps.
/// </summary>
public sealed class RecipeContent
{
    public RecipeContent(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.RecipeNameMissing);
        Name = trimmed;
    }

    public string Name { get; }
    public string? Headline { get; init; }

    /// <summary>File name in the recipe's folder.</summary>
    public string? Picture { get; init; }

    public TimeSpan? CookingTime { get; init; }
    public int? CaloriesPerServing { get; init; }
    public IReadOnlyList<RecipeIngredient> Ingredients { get; init; } = [];
    public IReadOnlyList<RecipeStep> Steps { get; init; } = [];
    public IReadOnlyList<string> Utensils { get; init; } = [];
    public IReadOnlyList<Nutrient> Nutrition { get; init; } = [];

    /// <summary>Null: the source gives no allergen data, which is not the same as no allergens.</summary>
    public RecipeAllergens? Allergens { get; init; }

    /// <summary>Null: the source does not call it vegetarian or vegan.</summary>
    public Diet? Diet { get; init; }

    public IReadOnlyList<string> Cuisines { get; init; } = [];
    public IReadOnlyList<string> Categories { get; init; } = [];

    /// <summary>Good enough to be proposed.</summary>
    public bool IsComplete => Ingredients.Count > 0 && Steps.Count > 0 && Picture is not null;

    /// <summary>True if ingredients, steps or the picture of the earlier content are gone altogether.</summary>
    public bool HasLost(RecipeContent earlier) =>
        (earlier.Ingredients.Count > 0 && Ingredients.Count == 0)
        || (earlier.Steps.Count > 0 && Steps.Count == 0)
        || (earlier.Picture is not null && Picture is null);

    /// <summary>The same content, naming only the files that are there.</summary>
    public RecipeContent WithFilesOnly(IReadOnlySet<string> files)
    {
        string? Kept(string? file) => file is not null && files.Contains(file) ? file : null;

        return new RecipeContent(Name)
        {
            Headline = Headline,
            Picture = Kept(Picture),
            CookingTime = CookingTime,
            CaloriesPerServing = CaloriesPerServing,
            Ingredients = [.. Ingredients.Select(i => new RecipeIngredient(i.Name, i.Amounts, Kept(i.Picture)))],
            Steps = [.. Steps.Select(s => new RecipeStep(s.Text, Kept(s.Picture), s.Title))],
            Utensils = Utensils,
            Nutrition = Nutrition,
            Allergens = Allergens,
            Diet = Diet,
            Cuisines = Cuisines,
            Categories = Categories,
        };
    }

    /// <summary>
    /// One entry per ingredient; null: not used for these servings, as another one takes its place. HelloFresh
    /// swaps packs that way, such as one cream for 2 servings and another for 3 and 4.
    /// </summary>
    public IReadOnlyList<ScaledIngredient?> Scaled(int servings)
    {
        var given = Ingredients.SelectMany(i => i.Amounts.Keys).Distinct().Order().ToList();
        var closest = given.LastOrDefault(s => s <= servings, given.FirstOrDefault());
        return [.. Ingredients.Select(i => IsSwappedOut(i, closest) ? null : new ScaledIngredient(i.Name, i.For(servings)))];
    }

    // without a replacement, a missing amount is a gap in the source and is calculated
    private bool IsSwappedOut(RecipeIngredient ingredient, int servings) =>
        ingredient.Amounts.Count > 0
        && !ingredient.Amounts.ContainsKey(servings)
        && Ingredients.Any(other => other.Amounts.ContainsKey(servings)
            && !other.Amounts.Keys.Any(ingredient.Amounts.ContainsKey));
}
