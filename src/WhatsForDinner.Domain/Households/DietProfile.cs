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
        return (Diet is not { } diet || catalogue.Suits(recipe, diet))
            && SuitsAllergies(recipe, matches, catalogue)
            && !matches.SelectMany(m => m.Ingredients)
                .Any(i => NeverEat.Contains(i.Id) || catalogue.BoughtFor(i).Any(b => NeverEat.Contains(b.Id)));
    }

    private bool SuitsAllergies(RecipeContent recipe, List<IngredientMatch> matches, IngredientCatalogue catalogue)
    {
        if (Allergies.Count == 0) return true;
        // the source leaves out what it expects at home, so neither side is enough on its own
        if (recipe.Allergens is null or { IsIncomplete: true } || matches.Exists(m => !m.IsComplete)) return false;
        var allergens = catalogue.AllergensOf(recipe)!;
        if (Allergies.Overlaps(allergens.Contained)) return false;
        return !AvoidTraces || !(allergens.HasUnspecifiedTraces || Allergies.Overlaps(allergens.Traces));
    }
}
