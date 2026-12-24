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
        new Ingredient("butter", "butter")
            { Kind = IngredientKind.OtherAnimal, Aisle = Aisle.Dairy, Allergens = [Allergen.Milk] },
        new Ingredient("star-stock", "star stock")
            { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, Allergens = [Allergen.Celery] },
        new Ingredient("star-cube", "star cube")
        {
            Kind = IngredientKind.Plant, Aisle = Aisle.Spices, Allergens = [Allergen.Gluten], SubstituteId = "star-stock",
        },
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
    [InlineData(Allergen.Milk, "butter")]
    [InlineData(Allergen.Milk, "rice/butter")]
    [InlineData(Allergen.Milk, "butter/comet dust")]
    [InlineData(Allergen.Gluten, "star cube")]
    [InlineData(Allergen.Celery, "star cube")]
    public void An_allergy_also_counts_what_the_catalogue_knows_of_an_ingredient_and_its_substitute(
        Allergen allergy, string name) =>
        Assert.False(new DietProfile(null, [allergy], false, []).Allows(Dish(null, new([], [], false), name), Catalogue));

    [Theory]
    [InlineData("rice,mint", true)]
    [InlineData("rice,comet dust", false)]
    [InlineData("rice/comet dust", false)]
    public void An_allergy_rules_out_recipes_with_an_unknown_ingredient(string names, bool allowed)
    {
        var recipe = Dish(null, new([], [], false), names.Split(','));

        Assert.Equal(allowed, new DietProfile(null, [Allergen.Nuts], false, []).Allows(recipe, Catalogue));
        Assert.True(DietProfile.Empty.Allows(recipe, Catalogue));
    }

    [Fact]
    public void The_catalogue_adds_to_the_sources_allergens_and_removes_none()
    {
        var known = Catalogue.AllergensOf(Dish(null, new([Allergen.Soy], [Allergen.Milk, Allergen.Nuts], true),
            "butter", "rice"))!;

        Assert.Equal([Allergen.Soy, Allergen.Milk], known.Contained.Order());
        Assert.Equal([Allergen.Nuts], known.TracesOnly);
        Assert.True(known.HasUnspecifiedTraces);
    }

    [Fact]
    public void Without_data_of_the_source_a_recipe_stays_out_whatever_the_catalogue_knows()
    {
        var recipe = Dish(null, null, "butter");

        Assert.False(new DietProfile(null, [Allergen.Nuts], false, []).Allows(recipe, Catalogue));
        Assert.Equal([Allergen.Milk], Catalogue.AllergensOf(recipe)!.Contained);
        Assert.Null(Catalogue.AllergensOf(Dish(null, null, "rice", "comet dust")));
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
    public void Incomplete_data_of_the_source_rules_a_recipe_out_for_every_allergy_and_stays_marked()
    {
        var dish = Dish(null, new([Allergen.Nuts], [], false, isIncomplete: true), "butter");

        Assert.False(new DietProfile(null, [Allergen.Fish], false, []).Allows(dish, Catalogue));
        Assert.True(DietProfile.Empty.Allows(dish, Catalogue));
        Assert.True(Catalogue.AllergensOf(dish)!.IsIncomplete);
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
