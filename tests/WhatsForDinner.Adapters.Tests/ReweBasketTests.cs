using System.Text.Json;
using WhatsForDinner.Adapters.Rewe;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Tests;

public class ReweBasketTests
{
    [Fact]
    public void Sends_the_list_as_one_recipe_for_one_serving()
    {
        var form = new ReweBasket().FormFor(new IsoWeek(2026, 53),
        [
            Item("Karotte", new(2, Unit.Piece), new(200, Unit.Gram)),
            Item("Olivenöl", new Amount(2.5m, Unit.Tablespoon)),
            Item("Radieschen", new Amount(1, Unit.Of("Bund"))),
            Item("Mondkraut"),
        ]);

        Assert.Equal("https://www.rewe.de/api/recipes/mapping?servings=1", form.Action.AbsoluteUri);
        Assert.Equal("data", form.Field);
        var recipe = JsonDocument.Parse(form.Value).RootElement;
        Assert.Equal("Recipe", recipe.GetProperty("@type").GetString());
        Assert.Equal("Einkauf KW 53", recipe.GetProperty("name").GetString());
        Assert.Equal("1", recipe.GetProperty("recipeYield").GetString());
        Assert.Equal(["2 Karotte", "200 g Karotte", "2.5 EL Olivenöl", "1 Bund Radieschen", "Mondkraut"],
            recipe.GetProperty("recipeIngredient").EnumerateArray().Select(i => i.GetString()));
    }

    [Theory]
    [InlineData("Naan-Brot", "Naan")]
    [InlineData("sweet chili soße", "Sweetchilisauce")]
    [InlineData("Korma-Paste", "Kormapaste")]
    [InlineData("Tikka-Masala-Paste", "Tikkamasalapaste")]
    [InlineData("rote Curry Paste", "rote Currypaste")]
    [InlineData("Udon-Nudeln", "Udonnudeln")]
    [InlineData("veganes Hack", "Vegan Hack")]
    [InlineData("Vegane Mayonnaise", "Vegan Mayonnaise")]
    [InlineData("Crème fraîche, Bio", "Crème fraîche, Bio")]
    public void Names_are_worded_so_that_REWE_does_not_drop_the_word_that_matters(string name, string expected) =>
        Assert.Equal([expected], ReweWording.LinesFor(Item(name)));

    private static ShoppingItem Item(string name, params Amount[] amounts) =>
        new(name, name, null, false, amounts, false);
}
