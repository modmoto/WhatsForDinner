namespace WhatsForDinner.Contracts;

/// <summary>The German names of allergens, the same in the app and in the PDF.</summary>
public static class AllergenTexts
{
    public static string Of(string code) => code switch
    {
        "Gluten" => "Gluten",
        "Crustaceans" => "Krebstiere",
        "Eggs" => "Eier",
        "Fish" => "Fisch",
        "Peanuts" => "Erdnüsse",
        "Soy" => "Soja",
        "Milk" => "Milch",
        "Nuts" => "Schalenfrüchte",
        "Celery" => "Sellerie",
        "Mustard" => "Senf",
        "Sesame" => "Sesam",
        "Sulphites" => "Sulfite",
        "Lupin" => "Lupinen",
        "Molluscs" => "Weichtiere",
        _ => code,
    };
}
