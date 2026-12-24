using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class DietProfileTests
{
    private static readonly IngredientCatalogue Catalogue = new(
    [
        Ingredient("rice", IngredientKind.Plant),
        Ingredient("mint", IngredientKind.Plant),
        Ingredient("cheese", IngredientKind.OtherAnimal),
        Ingredient("ham", IngredientKind.Meat),
        new Ingredient("moon-mix", "moon mix") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "mint" },
    ]);

    [Fact]
    public void An_empty_profile_allows_everything() =>
        Assert.True(DietProfile.Empty.Allows(Dish(null, null, "ham", "comet dust"), Catalogue));

    [Theory]
    [InlineData(Diet.Vegetarian, Diet.Vegetarian, true)]
    [InlineData(Diet.Vegetarian, Diet.Vegan, true)]
    [InlineData(Diet.Vegan, Diet.Vegan, true)]
    [InlineData(Diet.Vegan, Diet.Vegetarian, false)]
    [InlineData(Diet.Vegetarian, null, false)]
    public void The_recipes_tag_decides_first(Diet wanted, Diet? tag, bool allowed) =>
        Assert.Equal(allowed, Eats(wanted).Allows(Dish(tag, null, "comet dust"), Catalogue));

    [Theory]
    [InlineData(Diet.Vegetarian, "rice,cheese", true)]
    [InlineData(Diet.Vegetarian, "rice,ham", false)]
    [InlineData(Diet.Vegan, "rice,mint", true)]
    [InlineData(Diet.Vegan, "rice,cheese", false)]
    [InlineData(Diet.Vegetarian, "rice,comet dust", false)]
    [InlineData(Diet.Vegetarian, "rice/comet dust", false)]
    [InlineData(Diet.Vegetarian, "rice/ham", false)]
    [InlineData(Diet.Vegetarian, "", false)]
    public void Without_a_fitting_tag_all_ingredients_must_be_known_and_suit(Diet wanted, string names, bool allowed) =>
        Assert.Equal(allowed, Eats(wanted).Allows(
            Dish(null, null, names.Split(',', StringSplitOptions.RemoveEmptyEntries)), Catalogue));

    [Fact]
    public void A_vegetarian_dish_of_plants_only_is_vegan() =>
        Assert.True(Eats(Diet.Vegan).Allows(Dish(Diet.Vegetarian, null, "rice"), Catalogue));

    [Fact]
    public void An_allergy_rules_out_what_contains_it_and_what_has_no_data()
    {
        var profile = new DietProfile(null, [Allergen.Milk, Allergen.Nuts], false, []);

        Assert.False(profile.Allows(Dish(null, new([Allergen.Nuts, Allergen.Soy], [], false)), Catalogue));
        Assert.False(profile.Allows(Dish(null, null), Catalogue));
        Assert.True(profile.Allows(Dish(null, new([Allergen.Soy], [], false)), Catalogue));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    public void Traces_only_count_if_switched_on(bool avoidTraces, bool traceOfAllergy, bool unspecified)
    {
        var profile = new DietProfile(null, [Allergen.Milk], avoidTraces, []);

        Assert.Equal(traceOfAllergy, profile.Allows(Dish(null, new([], [Allergen.Milk], false)), Catalogue));
        Assert.Equal(unspecified, profile.Allows(Dish(null, new([], [], true)), Catalogue));
        Assert.True(profile.Allows(Dish(null, new([], [Allergen.Soy], false)), Catalogue));
    }

    [Fact]
    public void Traces_do_not_matter_without_an_allergy()
    {
        var profile = new DietProfile(null, [], true, []);

        Assert.True(profile.Allows(Dish(null, new([], [Allergen.Milk], true)), Catalogue));
        Assert.True(profile.Allows(Dish(null, null), Catalogue));
    }

    [Theory]
    [InlineData("rice,mint", false)]
    [InlineData("rice/mint", false)]
    [InlineData("mint/comet dust", false)]
    [InlineData("moon mix", false)]
    [InlineData("rice,comet dust", true)]
    public void Never_eat_rules_out_the_ingredient_also_as_a_part_or_a_substitute(string names, bool allowed) =>
        Assert.Equal(allowed,
            new DietProfile(null, [], false, ["mint"]).Allows(Dish(Diet.Vegan, null, names.Split(',')), Catalogue));

    [Fact]
    public void Never_eat_also_rules_out_an_ingredient_that_gets_substituted() =>
        Assert.False(new DietProfile(null, [], false, ["moon-mix"]).Allows(Dish(null, null, "moon mix"), Catalogue));

    private static DietProfile Eats(Diet diet) => new(diet, [], false, []);

    private static RecipeContent Dish(Diet? tag, RecipeAllergens? allergens, params string[] ingredients) => new("Dish")
    {
        Diet = tag,
        Allergens = allergens,
        Ingredients = [.. ingredients.Select(i => new RecipeIngredient(i, new Dictionary<int, Amount>()))],
    };

    private static Ingredient Ingredient(string id, IngredientKind kind) =>
        new(id, id) { Kind = kind, Aisle = Aisle.Produce };
}
