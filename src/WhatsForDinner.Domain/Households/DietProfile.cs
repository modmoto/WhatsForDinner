using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Households;

/// <summary>What the household does not eat. A recipe the profile does not allow is neither proposed nor listed.</summary>
public sealed class DietProfile(
    Diet? diet, IEnumerable<Allergen> allergies, bool avoidTraces, IEnumerable<string> neverEat)
{
    public static readonly DietProfile Empty = new(null, [], false, []);

    /// <summary>Null: everything is eaten.</summary>
    public Diet? Diet { get; } = diet;

    /// <summary>Also intolerances.</summary>
    public IReadOnlySet<Allergen> Allergies { get; } = allergies.ToHashSet();

    /// <summary>Allergies also rule out recipes that may contain traces.</summary>
    public bool AvoidTraces { get; } = avoidTraces;

    /// <summary>Ids of ingredients.</summary>
    public IReadOnlySet<string> NeverEat { get; } = neverEat.ToHashSet();

    /// <summary>What is not known counts against the recipe for diet and allergies, but not for NeverEat.</summary>
    public bool Allows(RecipeContent recipe, IngredientCatalogue catalogue)
    {
        List<IngredientMatch> matches = [.. recipe.Ingredients.Select(i => catalogue.Match(i.Name))];
        return SuitsDiet(recipe.Diet, matches)
            && SuitsAllergies(recipe, catalogue)
            && !matches.SelectMany(m => m.Ingredients)
                .Any(i => NeverEat.Contains(i.Id) || NeverEat.Contains(catalogue.ToBuy(i).Id));
    }

    private bool SuitsDiet(Diet? tag, List<IngredientMatch> matches)
    {
        if (Diet is not { } diet || tag == diet || tag == Recipes.Diet.Vegan) return true;
        return matches.Count > 0 && matches.All(m => m.IsComplete && m.Ingredients.All(i => i.Suits(diet)));
    }

    private bool SuitsAllergies(RecipeContent recipe, IngredientCatalogue catalogue)
    {
        if (Allergies.Count == 0) return true;
        // the catalogue only adds: without data of the source the recipe stays out
        if (recipe.Allergens is null) return false;
        var allergens = catalogue.AllergensOf(recipe)!;
        if (Allergies.Overlaps(allergens.Contained)) return false;
        return !AvoidTraces || !(allergens.HasUnspecifiedTraces || Allergies.Overlaps(allergens.Traces));
    }
}
