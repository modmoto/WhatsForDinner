using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.HelloFresh;

internal sealed record SourceAllergen(string? Type, bool? TracesOf);

internal static class SourceAllergens
{
    private const string General = "maycontaintracesofallergens";
    private const string TracePrefix = "traces-of-";

    private static readonly Dictionary<string, Allergen> Types = new (Allergen Allergen, string Types)[]
    {
        (Allergen.Gluten, "gluten wheat rye barley oats spelt kamut khorasan"),
        (Allergen.Crustaceans, "crustaceans crustacean"),
        (Allergen.Eggs, "egg eggs"),
        (Allergen.Fish, "fish"),
        (Allergen.Peanuts, "peanuts peanut"),
        (Allergen.Soy, "soya soy"),
        (Allergen.Milk, "milk"),
        (Allergen.Nuts, "nuts almonds almond hazelnuts hazelnut walnuts walnut cashews cashew pecans pecan "
            + "pecan-nuts brazil-nuts macadamia pistachios pistachio"),
        (Allergen.Celery, "celery"),
        (Allergen.Mustard, "mustard"),
        (Allergen.Sesame, "sesame"),
        (Allergen.Sulphites, "sulphites"),
        (Allergen.Lupin, "lupin lupine"),
        (Allergen.Molluscs, "molluscs"),
    }.SelectMany(a => a.Types.Split(' ').Select(type => (type, a.Allergen)))
        .ToDictionary(a => a.type, a => a.Allergen);

    /// <summary>
    /// Null if the source lists nothing, or something we do not know: then we cannot tell what the dish contains.
    /// </summary>
    public static RecipeAllergens? Read(IReadOnlyList<SourceAllergen>? allergens)
    {
        if (allergens is null || allergens.Count == 0) return null;

        var contained = new List<Allergen>();
        var traces = new List<Allergen>();
        var general = false;
        foreach (var allergen in allergens)
        {
            var type = allergen.Type ?? "";
            if (type == General)
            {
                general = true;
                continue;
            }

            if (type.StartsWith(TracePrefix, StringComparison.Ordinal)) type = type[TracePrefix.Length..];
            if (!Types.TryGetValue(type, out var known)) return null;
            (allergen.TracesOf == true ? traces : contained).Add(known);
        }

        return new RecipeAllergens(contained, traces, general && traces.Count == 0);
    }
}
