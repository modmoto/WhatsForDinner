using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Web.Services;

/// <summary>The German texts for allergens, diets and wishes of a recipe.</summary>
public static class RecipeTexts
{
    public const string ToTaste = "nach Geschmack";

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

    /// <summary>Null: an ingredient the catalogue does not know.</summary>
    public static string Aisle(string? code) => code switch
    {
        "Produce" => "Obst & Gemüse",
        "Bakery" => "Brot & Backwaren",
        "Meat" => "Fleisch & Wurst",
        "Fish" => "Fisch",
        "Dairy" => "Milchprodukte & Eier",
        "Chilled" => "Kühlregal",
        "Frozen" => "Tiefkühl",
        "PastaAndGrains" => "Nudeln, Reis & Hülsenfrüchte",
        "CansAndJars" => "Konserven",
        "SaucesAndOils" => "Öl & Saucen",
        "Spices" => "Gewürze",
        "Baking" => "Backzutaten & Nüsse",
        "Spreads" => "Aufstriche & Frühstück",
        "Snacks" => "Snacks",
        "Drinks" => "Getränke",
        _ => "Sonstiges",
    };

    public static string Diet(string? code) => code switch
    {
        null => "Alles",
        "Vegetarian" => "Vegetarisch",
        "Vegan" => "Vegan",
        _ => code,
    };

    /// <summary>Null: no badge.</summary>
    public static string? Badge(string? code) => code switch
    {
        "New" => "Neu",
        "NeverCooked" => "Noch nie gekocht",
        _ => null,
    };

    public static string Wish(string code) => code switch
    {
        "Meat" => "Fleisch",
        "Fish" => "Fisch",
        "Vegetarian" => "Vegetarisch",
        "ReducedCalories" => "Kalorienarm",
        _ => code,
    };

    public static string Facts(int? minutes, int? calories, IngredientsAtHome? ingredients = null) =>
        string.Join(" · ", FactList(minutes, calories, ingredients));

    public static IEnumerable<string> FactList(int? minutes, int? calories, IngredientsAtHome? ingredients = null) => new[]
    {
        minutes is { } m ? $"{m} Min." : null,
        calories is { } c ? $"{c} kcal" : null,
        ingredients is { AtHome: > 0 } ? $"{ingredients.AtHome}/{ingredients.Total}\u00a0Zutaten\u00a0da" : null,
    }.OfType<string>();
}
