using System.Text.RegularExpressions;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public class IngredientAllergenTests
{
    /// <summary>Parts of names that give an allergen away, and names in which they do not. Both are patterns.</summary>
    private static readonly (Allergen Allergen, string Names, string? Except)[] ObviousAllergens =
    [
        (Allergen.Milk, "milch|butter|sahne|joghurt|käse|quark|schmand|cr[eè]me fra[iî]che|mozzarella|parmesan|feta|gouda|cheddar|mascarpone|ricotta",
            "kokos|hafer|mandel|soja|reismilch|erdnussbutter|butterbohne|butternuss|leberkäse|vegan|pflanzlich"),
        (Allergen.Eggs, @"\beier|\bei\b|eigelb|mayo", "eiertomate|vegan"),
        (Allergen.Gluten, "weizen|dinkel|gerste|mehl|brot|brötchen|semmel|panko|nudel|pasta|spaghetti|fusilli|fettuccine|rigatoni|penne|tortellini|lasagne|spätzle|couscous|bulgur|tortilla|buns|blätterteig|flammkuchen",
            "mehlig|mandelmehl|maismehl|reismehl|kichererbsenmehl|kartoffelmehl|buchweizen|glasnudel|reisnudel|konjak|mais-?tortilla|glutenfrei|senfmehl"),
        (Allergen.Soy, "soja|tofu|miso", null),
        (Allergen.Mustard, "senf", null),
        (Allergen.Celery, "sellerie|brühe|brühpulver|brühwürfel|bouillon", null),
        (Allergen.Sesame, "sesam|tahin", null),
        (Allergen.Peanuts, "erdnuss|erdnüsse", null),
        (Allergen.Nuts, "mandel|haselnuss|walnuss|cashew|pistazie|pekan|macadamia", null),
        (Allergen.Fish, @"fisch|lachs|sardelle|anchovi|pangasius|kabeljau|forelle|worcester",
            "schweinelachs|lachsschinken|tintenfisch|vegan"),
        (Allergen.Crustaceans, "garnele|shrimp|krebs|hummer\\b", "vegan"),
        (Allergen.Molluscs, "muschel|tintenfisch|calamari", "muschelnudel|vegan"),
        (Allergen.Sulphites, "essig|balsamico|weißwein|rotwein", null),
        (Allergen.Lupin, "lupine", null),
    ];

    private static IEnumerable<Allergen> Obvious(string name) =>
        ObviousAllergens
            .Where(rule => Has(name, rule.Names) && (rule.Except is null || !Has(name, rule.Except)))
            .Select(rule => rule.Allergen);

    [Fact]
    public void No_ingredient_lacks_an_allergen_its_names_give_away() =>
        Assert.Empty(
            from ingredient in IngredientFile.ReadShipped().All
            from name in ingredient.Aliases.Prepend(ingredient.Name)
            from allergen in Obvious(name)
            where !ingredient.Allergens.Contains(allergen)
            select $"'{ingredient.Id}': '{name}' needs {allergen}");

    [Theory]
    [InlineData("Kochsahne leicht", "Milk")]
    [InlineData("Ziegenfrischkäse", "Milk")]
    [InlineData("frische Eierspätzle", "Eggs,Gluten")]
    [InlineData("Semmelbrösel", "Gluten")]
    [InlineData("Gemüsebrühpulver", "Celery")]
    [InlineData("süßer Senf", "Mustard")]
    [InlineData("Haselnusskerne", "Nuts")]
    [InlineData("Lachsfilet", "Fish")]
    [InlineData("Kokosmilch", "")]
    [InlineData("Butternusskürbis", "")]
    [InlineData("Schweinelachssteaks", "")]
    [InlineData("mehligk. Kartoffeln", "")]
    [InlineData("Basmatireis", "")]
    public void Knows_which_names_give_an_allergen_away(string name, string allergens) =>
        Assert.Equal(allergens.Split(',', StringSplitOptions.RemoveEmptyEntries),
            Obvious(name).Select(a => a.ToString()).Order());

    [Theory]
    [InlineData("Butter", Allergen.Milk)]
    [InlineData("Milch", Allergen.Milk)]
    [InlineData("Eier", Allergen.Eggs)]
    [InlineData("Mehl", Allergen.Gluten)]
    [InlineData("mittelscharfer Senf", Allergen.Mustard)]
    [InlineData("Mayonnaise", Allergen.Eggs)]
    [InlineData("Sojasauce", Allergen.Soy)]
    [InlineData("Sojasauce", Allergen.Gluten)]
    [InlineData("Gemüsebrühpulver", Allergen.Celery)]
    [InlineData("Hühnerbrühe", Allergen.Celery)]
    public void What_is_expected_at_home_is_known_with_its_allergens(string name, Allergen allergen) =>
        Assert.Contains(allergen, Assert.Single(IngredientFile.ReadShipped().Match(name).Ingredients).Allergens);

    private static bool Has(string name, string pattern) =>
        Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
