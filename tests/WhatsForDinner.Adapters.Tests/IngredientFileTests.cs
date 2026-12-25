using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public class IngredientFileTests
{
    [Fact]
    public void The_shipped_file_is_valid() => Assert.NotEmpty(IngredientFile.ReadShipped().All);

    [Fact]
    public void HelloFresh_mixes_have_a_substitute_from_the_shop() =>
        Assert.All(
            IngredientFile.ReadShipped().All.Where(i => i.Aliases.Prepend(i.Name).Any(n => n.Contains("Hello "))),
            i => Assert.True(i.SubstituteId is not null, $"'{i.Id}' needs a substitute"));

    [Fact]
    public void Water_is_never_bought_and_salt_pepper_and_oil_are_staples()
    {
        var catalogue = IngredientFile.ReadShipped();

        Assert.Equal(Aisle.NotBought, Assert.Single(catalogue.Match("Wasser").Ingredients).Aisle);
        Assert.All(["Salz", "Pfeffer", "Öl", "Olivenöl"],
            name => Assert.True(Assert.Single(catalogue.Match(name).Ingredients).IsStaple, name));
    }

    [Fact]
    public void A_group_finds_each_of_its_kinds()
    {
        var catalogue = IngredientFile.ReadShipped();
        var wanted = IngredientFilter.Parse("group:Hackfleisch");

        Assert.All(["Rinderhackfleisch", "gemischtes Hackfleisch", "Hähnchenhack"], name => Assert.True(
            IngredientFilter.Matches(wanted, [.. catalogue.FilterKeys(new RecipeContent("Dish")
            {
                Ingredients = [new RecipeIngredient(name, new Dictionary<int, Amount>())],
            })]), name));
        Assert.Contains(catalogue.FilterChoices(), c => c.Key == "group:Hackfleisch");
    }

    [Fact]
    public void Spoons_and_ml_of_every_staple_convert_to_the_unit_of_its_pack() =>
        Assert.All(IngredientFile.ReadShipped().All.Where(i => i.IsStaple),
            i => Assert.True(i.GramsPerMilliliter is not null, $"'{i.Id}' needs gramsPerMl"));

    [Fact]
    public void Reads_all_fields()
    {
        var catalogue = IngredientFile.Read("""
            {"id":"moon-salt","name":"Moon salt","aliases":["Salt of the moon"],"kind":"Plant","aisle":"Spices","allergens":["Milk","Nuts"],"staple":true,"pack":"500 g","gramsPerMl":1.2}

            {"id":"star-mix","name":"Star mix","kind":"OtherAnimal","aisle":"Spices","allergens":[],"substitute":"moon-salt"}
            """);

        var salt = catalogue.Find("moon-salt")!;
        Assert.Equal(("Moon salt", IngredientKind.Plant, Aisle.Spices, true, new Amount(500, Unit.Gram)),
            (salt.Name, salt.Kind, salt.Aisle, salt.IsStaple, salt.Pack));
        Assert.Equal(1.2m, salt.GramsPerMilliliter);
        Assert.Equal(["Salt of the moon"], salt.Aliases);
        Assert.Equal([Allergen.Milk, Allergen.Nuts], salt.Allergens);
        Assert.Equal(salt, catalogue.ToBuy(catalogue.Find("star-mix")!));
    }

    [Theory]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","allergens":[]}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Moon","allergens":[]}""")]
    [InlineData("""{"id":"a","name":"A","kind":3,"aisle":"Meat","allergens":[]}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":[],"colour":"red"}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":[],"aliases":null}""")]
    [InlineData("""{"id":"a","name":" ","kind":"Plant","aisle":"Meat","allergens":[]}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":[],"pack":"1,5 kg"}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":[],"pack":"0 g"}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat"}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":null}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":["Moon"]}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":[1]}""")]
    [InlineData("""{"id":"a","name":"A","kind":"Plant","aisle":"Meat","allergens":["Milk, Eggs"]}""")]
    [InlineData("null")]
    [InlineData("no json")]
    public void Names_every_line_it_cannot_read(string line)
    {
        const string good = """{"id":"b","name":"B","kind":"Plant","aisle":"Meat","allergens":[]}""";

        var problems = Assert.Throws<InvalidCatalogueException>(
            () => IngredientFile.Read(string.Join('\n', good, line, good, line))).Problems;

        Assert.Equal(["line 2", "line 4"], problems.Select(p => p.Split(':')[0]));
    }
}
