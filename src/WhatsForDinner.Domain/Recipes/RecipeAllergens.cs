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
    IEnumerable<Allergen> contained, IEnumerable<Allergen> traces, bool hasUnspecifiedTraces,
    bool isIncomplete = false)
{
    public IReadOnlySet<Allergen> Contained { get; } = contained.ToHashSet();

    public IReadOnlySet<Allergen> Traces { get; } = traces.ToHashSet();

    /// <summary>Traces of allergens that are not contained anyway.</summary>
    public IEnumerable<Allergen> TracesOnly => Traces.Except(Contained);

    /// <summary>The source warns of traces without saying of what.</summary>
    public bool HasUnspecifiedTraces { get; } = hasUnspecifiedTraces;

    /// <summary>The source declares something we do not understand, so the dish may contain more than listed.</summary>
    public bool IsIncomplete { get; } = isIncomplete;
}
