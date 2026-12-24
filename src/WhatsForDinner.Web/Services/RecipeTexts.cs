using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Web.Services;

/// <summary>The German texts for amounts, units, allergens and wishes of a recipe.</summary>
public static class RecipeTexts
{
    public const string ToTaste = "nach Geschmack";

    /// <summary>A unit we do not know already has the source's German name.</summary>
    public static string Unit(string code) => code switch
    {
        "g" => "g",
        "ml" => "ml",
        "tbsp" => "EL",
        "tsp" => "TL",
        "piece" => "Stück",
        "pack" => "Packung",
        "sprig" => "Zweig",
        _ => code,
    };

    public static string Number(decimal value) => value.ToString("0.##");

    public static string Allergen(string code) => Enum.TryParse<Allergen>(code, out var allergen)
        ? allergen switch
        {
            Domain.Recipes.Allergen.Gluten => "Gluten",
            Domain.Recipes.Allergen.Crustaceans => "Krebstiere",
            Domain.Recipes.Allergen.Eggs => "Eier",
            Domain.Recipes.Allergen.Fish => "Fisch",
            Domain.Recipes.Allergen.Peanuts => "Erdnüsse",
            Domain.Recipes.Allergen.Soy => "Soja",
            Domain.Recipes.Allergen.Milk => "Milch",
            Domain.Recipes.Allergen.Nuts => "Schalenfrüchte",
            Domain.Recipes.Allergen.Celery => "Sellerie",
            Domain.Recipes.Allergen.Mustard => "Senf",
            Domain.Recipes.Allergen.Sesame => "Sesam",
            Domain.Recipes.Allergen.Sulphites => "Sulfite",
            Domain.Recipes.Allergen.Lupin => "Lupinen",
            Domain.Recipes.Allergen.Molluscs => "Weichtiere",
            _ => code,
        }
        : code;

    public static string Diet(string? code) => code switch
    {
        null => "Alles",
        "Vegetarian" => "Vegetarisch",
        "Vegan" => "Vegan",
        _ => code,
    };

    public static string Wish(string code) => code switch
    {
        "Meat" => "Fleisch",
        "Fish" => "Fisch",
        "Vegetarian" => "Vegetarisch",
        "ReducedCalories" => "Kalorienarm",
        _ => code,
    };

    public static string Facts(int? minutes, int? calories) => string.Join(" · ", new[]
    {
        minutes is { } m ? $"{m} Min." : null,
        calories is { } c ? $"{c} kcal pro Portion" : null,
    }.OfType<string>());
}
