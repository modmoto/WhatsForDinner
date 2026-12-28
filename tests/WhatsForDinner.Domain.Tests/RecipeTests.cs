using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class RecipeTests
{
    [Fact]
    public void A_contained_allergen_is_not_also_a_trace() =>
        Assert.Equal([Allergen.Soy],
            new RecipeAllergens([Allergen.Milk], [Allergen.Milk, Allergen.Soy], false).TracesOnly);

    [Fact]
    public void Lists_its_ingredients_for_the_chosen_servings()
    {
        var recipe = Recipe.Create(new HelloFreshSource("abc"), new RecipeContent(" Moon soup ")
        {
            Ingredients = [Ingredient("Moon rice", Unit.Gram, (2, 150), (4, 300)), new("Salt", Amounts(Unit.Gram))],
        });

        Assert.Equal("Moon soup", recipe.Content.Name);
        Assert.Equal(
            [new ScaledIngredient("Moon rice", new Amount(225, Unit.Gram)), new ScaledIngredient("Salt", null)],
            recipe.IngredientsFor(3));
    }

    [Theory]
    [InlineData(1, "Comet cream 13%")]
    [InlineData(2, "Comet cream 13%")]
    [InlineData(3, "Comet cream")]
    [InlineData(5, "Comet cream")]
    public void Lists_only_the_ingredient_that_takes_the_place_of_another(int servings, string expected)
    {
        var recipe = Recipe.Create(new HelloFreshSource("abc"), new RecipeContent("Moon soup")
        {
            Ingredients =
            [
                Ingredient("Comet cream 13%", Unit.Gram, (2, 100)),
                Ingredient("Comet cream", Unit.Gram, (3, 150), (4, 200)),
            ],
        });

        Assert.Equal(expected, Assert.Single(recipe.IngredientsFor(servings)).Name);
    }

    [Fact]
    public void Calculates_a_missing_amount_that_nothing_replaces()
    {
        var recipe = Recipe.Create(new HelloFreshSource("abc"), new RecipeContent("Moon soup")
        {
            Ingredients =
            [
                Ingredient("Moon noodles", Unit.Gram, (2, 200)),
                Ingredient("Moon rice", Unit.Gram, (2, 100), (4, 200)),
            ],
        });

        Assert.Equal(
            [new ScaledIngredient("Moon noodles", new Amount(400, Unit.Gram)),
                new ScaledIngredient("Moon rice", new Amount(200, Unit.Gram))],
            recipe.IngredientsFor(4));
    }

    [Theory]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(4, 20)]
    public void Takes_the_amount_of_the_source_when_it_has_one(int servings, int expected) =>
        AssertAmount(expected, Ingredient("Star herbs", Unit.Gram, (2, 10), (3, 20), (4, 20)), servings);

    [Theory]
    [InlineData(1, 50)]
    [InlineData(5, 225)]
    [InlineData(8, 360)]
    public void Scales_from_the_closest_servings_beyond_those_of_the_source(int servings, int expected) =>
        AssertAmount(expected, Ingredient("Comet cheese", Unit.Gram, (2, 100), (3, 150), (4, 180)), servings);

    [Theory]
    [InlineData(2, 450, 4, 3)]
    [InlineData(10, 1, 20, 15)]
    public void Replaces_an_amount_that_does_not_fit_between_its_neighbours(int two, int three, int four, int expected)
    {
        var ingredient = Ingredient("Space carrot", Unit.Piece, (2, two), (3, three), (4, four));

        AssertAmount(expected, ingredient, 3);
        AssertAmount(two, ingredient, 2);
        AssertAmount(four, ingredient, 4);
        Assert.Equal(three, ingredient.Amounts[3].Value);
    }

    [Fact]
    public void Does_not_mix_different_units()
    {
        var ingredient = new RecipeIngredient("Nebula beans", new Dictionary<int, Amount>
        {
            [2] = new(1, Unit.Pack),
            [4] = new(400, Unit.Gram),
        });

        Assert.Equal(new Amount(1.5m, Unit.Pack), ingredient.For(3));
        Assert.Equal(new Amount(800, Unit.Gram), ingredient.For(8));
    }

    [Fact]
    public void Keeps_a_unit_it_does_not_know()
    {
        Assert.Equal("Bund", Unit.Of(" Bund ").Code);
        Assert.Equal(Unit.Gram, Unit.Of("g"));
    }

    [Fact]
    public void Tells_unknown_allergens_from_none()
    {
        Assert.Null(new RecipeContent("Moon soup").Allergens);
        Assert.Empty(new RecipeAllergens([], [], hasUnspecifiedTraces: false).Contained);
    }

    [Fact]
    public void A_change_keeps_id_and_source()
    {
        var recipe = Recipe.Create(new HelloFreshSource("abc"), new RecipeContent("Moon soup"));
        var id = recipe.Id;

        recipe.Change(new RecipeContent("Mars soup"));

        Assert.Equal((id, new HelloFreshSource("abc"), "Mars soup"), (recipe.Id, recipe.Source, recipe.Content.Name));
    }

    [Fact]
    public void Refuses_invalid_input()
    {
        AssertError(DomainError.RecipeNameMissing, () => new RecipeContent(" "));
        AssertError(DomainError.StepTextMissing, () => new RecipeStep("", null));
        AssertError(DomainError.IngredientNameMissing, () => new RecipeIngredient(null, Amounts(Unit.Gram)));
        AssertError(DomainError.AmountNotPositive, () => new Amount(0, Unit.Gram));
        AssertError(DomainError.UnitMissing, () => Unit.Of(" "));
        AssertError(DomainError.ServingsOutOfRange, () => Ingredient("Moon rice", Unit.Gram, (0, 100)));
        AssertError(DomainError.ServingsOutOfRange, () => Ingredient("Moon rice", Unit.Gram, (2, 100)).For(0));
    }

    private static RecipeIngredient Ingredient(string name, Unit unit, params (int Servings, decimal Value)[] amounts) =>
        new(name, Amounts(unit, amounts));

    private static Dictionary<int, Amount> Amounts(Unit unit, params (int Servings, decimal Value)[] amounts) =>
        amounts.ToDictionary(a => a.Servings, a => new Amount(a.Value, unit));

    private static void AssertAmount(decimal expected, RecipeIngredient ingredient, int servings) =>
        Assert.Equal(expected, ingredient.For(servings)?.Value);

    private static void AssertError(DomainError expected, Func<object?> action) =>
        Assert.Equal(expected, Assert.Throws<DomainException>(() => action()).Error);
}
