using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class IngredientCatalogueTests
{
    private static readonly Ingredient Mint = Plant("minze", "Minze");
    private static readonly Ingredient Oregano = Plant("oregano", "Oregano", "Oregano, frisch");

    [Theory]
    [InlineData("Oregano")]
    [InlineData(" oregano  FRISCH ")]
    [InlineData("Oregano (frisch)")]
    public void Knows_an_ingredient_by_all_its_names(string name)
    {
        var match = new IngredientCatalogue([Mint, Oregano]).Match(name);

        Assert.True(match.IsComplete);
        Assert.Equal([Oregano], match.Ingredients);
    }

    [Fact]
    public void Splits_a_name_for_two_ingredients()
    {
        var catalogue = new IngredientCatalogue([Mint, Oregano]);

        Assert.Equal([Oregano, Mint], catalogue.Match("Oregano/Minze").Ingredients);
        Assert.Equal([Mint], catalogue.Match("Minze / minze").Ingredients);
    }

    [Fact]
    public void A_known_name_with_a_slash_is_one_ingredient()
    {
        var mixed = Plant("kraeuter", "Kräuter", "Oregano/Minze");

        Assert.Equal([mixed], new IngredientCatalogue([Mint, Oregano, mixed]).Match("Oregano/Minze").Ingredients);
    }

    [Theory]
    [InlineData("Minz", "Minz")]
    [InlineData("Minze/Mondkraut", "Mondkraut")]
    [InlineData("/", "/")]
    public void Says_what_it_does_not_know(string name, string missing)
    {
        var match = new IngredientCatalogue([Mint, Oregano]).Match(name);

        Assert.False(match.IsComplete);
        Assert.Equal([missing], match.UnknownParts);
    }

    [Fact]
    public void Buys_the_substitute_where_there_is_one()
    {
        var mix = new Ingredient("mix", "Mix") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "minze" };
        var catalogue = new IngredientCatalogue([mix, Mint]);

        Assert.Equal((Mint, Mint), (catalogue.ToBuy(mix), catalogue.ToBuy(Mint)));
    }

    [Theory]
    [InlineData(IngredientKind.Plant, true, true)]
    [InlineData(IngredientKind.OtherAnimal, true, false)]
    [InlineData(IngredientKind.Fish, false, false)]
    [InlineData(IngredientKind.Meat, false, false)]
    public void The_kind_decides_on_the_diet(IngredientKind kind, bool vegetarian, bool vegan)
    {
        var ingredient = new Ingredient("a", "A") { Kind = kind, Aisle = Aisle.Dairy };

        Assert.Equal((vegetarian, vegan), (ingredient.Suits(Diet.Vegetarian), ingredient.Suits(Diet.Vegan)));
    }

    [Fact]
    public void Names_every_problem()
    {
        var problems = Assert.Throws<InvalidCatalogueException>(() => new IngredientCatalogue(
        [
            Plant("Käse", "Cheese"),
            Plant("tea", "Tea"),
            Plant("tea", "Green tea"),
            Plant("dots", "..."),
            Plant("mint", "Mint", "TEA"),
            new("salt", "Salt") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, IsStaple = true },
            new("water", "Water") { Kind = IngredientKind.Plant, Aisle = Aisle.NotBought, IsStaple = true, Pack = new(1, Unit.Milliliter) },
            new("jam", "Jam") { Kind = IngredientKind.Plant, Aisle = Aisle.Spreads, Pack = new(1, Unit.Pack) },
            new("honey", "Honey") { Kind = IngredientKind.OtherAnimal, Aisle = Aisle.Spreads, GramsPerMilliliter = 0 },
            new("mix", "Mix") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "gone" },
            new("mix-2", "Mix 2") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "mix" },
            new("mix-3", "Mix 3") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "ham" },
            new("ham", "Ham") { Kind = IngredientKind.Meat, Aisle = Aisle.Meat },
        ])).Problems;

        Assert.Equal(
        [
            "'Käse' (Cheese): an id has only a-z, 0-9 and single hyphens",
            "'tea': the id is used twice",
            "'dots': the name '...' has no letters",
            "'mint': the name 'TEA' already belongs to 'tea'",
            "'salt': a staple needs a pack",
            "'water': a staple is bought, so it needs another aisle",
            "'jam': a pack is measured in g, ml or piece, not in 'pack'",
            "'honey': gramsPerMl has to be more than 0",
            "'mix': there is no substitute 'gone'",
            "'mix-2': the substitute 'mix' is nothing a shop sells itself",
            "'mix-3': the substitute 'ham' suits fewer diets",
        ], problems);
    }

    private static Ingredient Plant(string id, string name, params string[] aliases) =>
        new(id, name) { Kind = IngredientKind.Plant, Aisle = Aisle.Produce, Aliases = aliases };
}
