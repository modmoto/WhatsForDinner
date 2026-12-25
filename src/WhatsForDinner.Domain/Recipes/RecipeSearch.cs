namespace WhatsForDinner.Domain.Recipes;

/// <summary>What one looks for in the recipes. Without a value, a part does not narrow the result.</summary>
public sealed class RecipeSearch(string? category, string? cuisine, string? text, string? ingredients = null)
{
    // tags of the source that are no kind of dish: they get stale or the sorting replaces them
    private static readonly string[] NoCategories = ["Neu", "Kalorien im Blick"];

    private readonly string[] _words =
        (text ?? "").Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Keys of the <see cref="IngredientFilter"/>.</summary>
    public IReadOnlyList<string> Ingredients { get; } = IngredientFilter.Parse(ingredients);

    public static IEnumerable<string> CategoriesOf(RecipeContent recipe) => recipe.Categories.Except(NoCategories);

    /// <summary>Every word has to be in the name, the headline or an ingredient.</summary>
    public bool Finds(RecipeContent recipe) =>
        (string.IsNullOrEmpty(category) || CategoriesOf(recipe).Contains(category))
        && (string.IsNullOrEmpty(cuisine) || recipe.Cuisines.Contains(cuisine))
        && _words.All(word => Holds(recipe.Name, word) || Holds(recipe.Headline, word)
                                                       || recipe.Ingredients.Any(i => Holds(i.Name, word)));

    /// <summary>Such results come first.</summary>
    public bool IsInName(RecipeContent recipe) => _words.All(word => Holds(recipe.Name, word));

    private static bool Holds(string? text, string word) =>
        text?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
}
