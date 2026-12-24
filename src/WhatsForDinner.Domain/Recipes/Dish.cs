using System.Text.RegularExpressions;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>The source has many versions of a dish: the same name and nearly the same ingredients.</summary>
public static partial class Dish
{
    /// <summary>Share of all ingredient names of two recipes that both have.</summary>
    public const double SameIngredients = 0.8;

    /// <summary>A portion variant is the same dish.</summary>
    [GeneratedRegex(@"\b(große\s+portion|doppelt\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Portion();

    public static string NameOf(string name) =>
        string.Join(' ', Portion().Replace(name, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Trim(' ', '&', ':', '-', ',').ToLowerInvariant();

    public static bool HasSameIngredients(RecipeContent one, RecipeContent other)
    {
        var first = NamesOf(one);
        var second = NamesOf(other);
        var both = first.Count(second.Contains);
        var all = first.Count + second.Count - both;
        return all == 0 || both >= SameIngredients * all;
    }

    /// <summary>One recipe of each dish: the first one given.</summary>
    public static IReadOnlyList<Recipe> OneEach(IEnumerable<Recipe> preferredFirst)
    {
        var taken = new Dictionary<string, List<RecipeContent>>();
        var one = new List<Recipe>();
        foreach (var recipe in preferredFirst)
        {
            var name = NameOf(recipe.Content.Name);
            if (!taken.TryGetValue(name, out var versions)) taken[name] = versions = [];
            else if (versions.Any(v => HasSameIngredients(v, recipe.Content))) continue;

            versions.Add(recipe.Content);
            one.Add(recipe);
        }

        return one;
    }

    private static HashSet<string> NamesOf(RecipeContent content) =>
        content.Ingredients.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
