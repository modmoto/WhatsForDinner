using WhatsForDinner.Domain.Pantry;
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
    public void Every_aisle_of_the_list_has_a_heading_of_its_own()
    {
        var headings = Enum.GetValues<Aisle>().Where(a => a != Aisle.NotBought)
            .Select(a => RecipeTexts.Aisle(a.ToString())).ToList();

        Assert.DoesNotContain(RecipeTexts.Aisle(null), headings);
        Assert.Equal(headings, headings.Distinct());
    }

    [Fact]
    public void Facts_that_are_missing_leave_no_gap()
    {
        Assert.Equal("30 Min.", RecipeTexts.Facts(30, null));
        Assert.Equal("", RecipeTexts.Facts(null, null));
        Assert.Equal("30 Min. · 0/10\u00a0Zutaten\u00a0da", RecipeTexts.Facts(30, null, new(0, 10)));
        Assert.Equal("30 Min.", RecipeTexts.Facts(30, null, new(0, 0)));
        Assert.Equal("6/12\u00a0Zutaten\u00a0da", RecipeTexts.Facts(null, null, new(6, 12)));
    }
}
