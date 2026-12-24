namespace WhatsForDinner.Domain.Recipes;

/// <summary>The 14 allergens that have to be declared in the EU.</summary>
public enum Allergen
{
    Gluten,
    Crustaceans,
    Eggs,
    Fish,
    Peanuts,
    Soy,
    Milk,
    Nuts,
    Celery,
    Mustard,
    Sesame,
    Sulphites,
    Lupin,
    Molluscs,
}

public sealed class RecipeAllergens(
    IEnumerable<Allergen> contained, IEnumerable<Allergen> traces, bool hasUnspecifiedTraces)
{
    public IReadOnlySet<Allergen> Contained { get; } = contained.ToHashSet();
    public IReadOnlySet<Allergen> Traces { get; } = traces.ToHashSet();

    /// <summary>The source warns of traces without saying of what.</summary>
    public bool HasUnspecifiedTraces { get; } = hasUnspecifiedTraces;
}
