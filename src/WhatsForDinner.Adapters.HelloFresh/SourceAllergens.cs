using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.HelloFresh;

internal sealed record SourceAllergen(string? Type, bool? TracesOf);

internal static class SourceAllergens
{
    private const string General = "maycontaintracesofallergens";
    private const string TracePrefix = "traces-of-";

    private static readonly Dictionary<string, Allergen> Types = new (Allergen Allergen, string Types)[]
    {
        (Allergen.Gluten, "gluten wheat rye barley oats spelt kamut khorasan cereals-containing-gluten "
            + "gluten-containing-grains-barley-or-products"),
        (Allergen.Crustaceans, "crustaceans crustacean crustaceans-non-is"),
        (Allergen.Eggs, "egg eggs egg-non-is"),
        (Allergen.Fish, "fish"),
        (Allergen.Peanuts, "peanuts peanut"),
        (Allergen.Soy, "soya soy"),
        (Allergen.Milk, "milk milk-non-is"),
        (Allergen.Nuts, "nuts almonds almond hazelnuts hazelnut walnuts walnut cashews cashew pecans pecan "
            + "almonds-non-is cashew_nuts pecan_nuts pecan-nuts brazil-nuts brazil_nuts macadamia pistachios pistachio"),
        (Allergen.Celery, "celery"),
        (Allergen.Mustard, "mustard"),
        (Allergen.Sesame, "sesame"),
        (Allergen.Sulphites, "sulphites sulfite sulfur-dioxide-or-sulfite sulfur-dioxide-and-sulfites"),
        (Allergen.Lupin, "lupin lupine"),
        (Allergen.Molluscs, "molluscs"),
    }.SelectMany(a => a.Types.Split(' ').Select(type => (type, a.Allergen)))
        .ToDictionary(a => a.type, a => a.Allergen);

    /// <summary>
    /// Types we do not know mark the result as incomplete. Null if the source lists nothing we know.
    /// </summary>
    public static RecipeAllergens? Read(IReadOnlyList<SourceAllergen>? allergens)
    {
        if (allergens is null || allergens.Count == 0) return null;

        var contained = new List<Allergen>();
        var traces = new List<Allergen>();
        var general = false;
        var incomplete = false;
        foreach (var allergen in allergens)
        {
            var type = allergen.Type ?? "";
            if (type == General)
            {
                general = true;
                continue;
            }

            if (type.StartsWith(TracePrefix, StringComparison.Ordinal)) type = type[TracePrefix.Length..];
            if (Types.TryGetValue(type, out var known))
                (allergen.TracesOf == true ? traces : contained).Add(known);
            else
                incomplete = true;
        }

        if (contained.Count == 0 && traces.Count == 0 && !general) return null;
        return new RecipeAllergens(contained, traces, general && traces.Count == 0, incomplete);
    }
}
