using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Web.Services;

namespace WhatsForDinner.Domain.Tests;

public class RecipeTextsTests
{
    [Fact]
    public void Every_wish_has_a_german_text() =>
        Assert.All(Enum.GetNames<DishWish>(), code => Assert.NotEqual(code, RecipeTexts.Wish(code)));

    [Fact]
    public void Every_allergen_has_a_german_text() =>
        Assert.All(Enum.GetNames<Allergen>().Except(["Gluten"]),
            code => Assert.NotEqual(code, RecipeTexts.Allergen(code)));

    [Fact]
    public void Units_are_german_and_unknown_ones_keep_their_name()
    {
        Assert.Equal("EL", RecipeTexts.Unit(Unit.Tablespoon.Code));
        Assert.Equal("Bund", RecipeTexts.Unit("Bund"));
    }

    [Fact]
    public void Facts_that_are_missing_leave_no_gap()
    {
        Assert.Equal("30 Min.", RecipeTexts.Facts(30, null));
        Assert.Equal("", RecipeTexts.Facts(null, null));
    }
}
