using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Domain.Tests;

public class ShoppingListTests
{
    private static readonly IngredientCatalogue Catalogue = new(
    [
        Buy("oel", "Öl", Aisle.SaucesAndOils, staple: true),
        Buy("reis", "Reis", Aisle.PastaAndGrains),
        Buy("karotte", "Karotte", Aisle.Produce, aliases: "Möhre"),
        Buy("petersilie", "Petersilie", Aisle.Produce),
        Buy("minze", "Minze", Aisle.Produce),
        Buy("cajun", "Cajun-Gewürz", Aisle.Spices),
        Buy("hello-cajun", "Hello Cajun", Aisle.Spices, substitute: "cajun"),
        Buy("hello-fuego", "Hello Fuego", Aisle.Spices, substitute: "cajun"),
        Buy("wasser", "Wasser", Aisle.NotBought),
        new Ingredient("milch", "Milch")
            { Kind = IngredientKind.OtherAnimal, Aisle = Aisle.Dairy, GramsPerMilliliter = 1 },
        new Ingredient("kartoffel", "Kartoffel")
        {
            Kind = IngredientKind.Plant, Aisle = Aisle.Produce, Pack = new(2000, Unit.Gram), GramsPerPiece = 100,
        },
        new Ingredient("brokkoli", "Brokkoli")
        {
            Kind = IngredientKind.Plant, Aisle = Aisle.Produce, Pack = new(1, Unit.Piece), GramsPerPiece = 350,
        },
    ]);

    [Fact]
    public void Adds_up_the_same_ingredient_under_all_its_names()
    {
        Assert.Equal("200 g", Amounts(("Reis", 100, "g"), ("reis", 100, "g")));
        Assert.Equal("3 piece", Amounts(("Karotte", 1, "piece"), ("Möhre", 2, "piece")));
    }

    [Theory]
    [InlineData(100, "ml", 2, "tbsp", "130 ml")]
    [InlineData(10, "ml", 1, "tsp", "15 ml")]
    [InlineData(2, "tbsp", 1, "tbsp", "3 tbsp")]
    [InlineData(2, "tbsp", 1, "tsp", "2.5 tbsp")]
    [InlineData(1, "tsp", 1, "tsp", "2 tsp")]
    [InlineData(2, "tbsp", 10, "g", "10 g + 2 tbsp")]
    [InlineData(200, "g", 2, "piece", "2 piece + 200 g")]
    [InlineData(1, "Bund", 100, "g", "1 Bund + 100 g")]
    public void Adds_up_what_converts_and_keeps_the_rest_side_by_side(
        double first, string firstUnit, double second, string secondUnit, string expected) =>
        Assert.Equal(expected, Amounts(("Öl", first, firstUnit), ("Öl", second, secondUnit)));

    [Theory]
    [InlineData("Kartoffel", 2, "piece", "200 g")]
    [InlineData("Kartoffel", 400, "g", "400 g")]
    [InlineData("Brokkoli", 250, "g", "1 piece")]
    [InlineData("Brokkoli", 1, "piece", "1 piece")]
    public void Shows_pieces_and_weight_in_the_unit_of_the_pack(string name, double value, string unit, string expected) =>
        Assert.Equal(expected, Amounts((name, value, unit)));

    [Theory]
    [InlineData(0.5, 0.5, "piece", "1 piece")]
    [InlineData(0.5, 1, "piece", "2 piece")]
    [InlineData(1, 1.04, "piece", "2 piece")]
    [InlineData(1, 1.1, "piece", "3 piece")]
    [InlineData(0.01, 0.01, "piece", "1 piece")]
    [InlineData(0.5, 1, "pack", "2 pack")]
    [InlineData(33.3, 33.3, "g", "67 g")]
    [InlineData(0.25, 0.25, "Bund", "0.5 Bund")]
    public void Rounds_up_after_adding(double first, double second, string unit, string expected) =>
        Assert.Equal(expected, Amounts(("Karotte", first, unit), ("Karotte", second, unit)));

    [Fact]
    public void Splits_two_ingredients_and_gives_each_the_whole_amount()
    {
        var list = List(("Petersilie/Minze", 10, "g"), ("Minze", 5, "g"));

        Assert.Equal(["Minze 15 g", "Petersilie 10 g"], list.Items.Select(Text));
    }

    [Fact]
    public void Buys_the_substitute_once_for_all_it_stands_for()
    {
        Assert.Equal(["Cajun-Gewürz 9 g"],
            List(("Hello Cajun", 4, "g"), ("Cajun-Gewürz", 5, "g")).Items.Select(Text));
        Assert.Equal(["Cajun-Gewürz 4 g"], List(("Hello Cajun/Hello Fuego", 4, "g")).Items.Select(Text));
    }

    [Fact]
    public void Lists_unknown_ingredients_under_the_name_of_the_recipe_at_the_end()
    {
        var list = List(("Mondkraut", 1, "piece"), ("mondkraut", 1, "piece"), ("Minze/Drachenblatt", 10, "g"),
            ("Öl", 10, "ml"));

        Assert.Equal(["Öl 10 ml", "Minze/Drachenblatt 10 g", "Mondkraut 2 piece"], list.Items.Select(Text));
        Assert.Equal([Aisle.SaucesAndOils, null, null], list.Items.Select(i => i.Aisle));
    }

    [Fact]
    public void Follows_the_way_through_the_shop_and_leaves_out_water()
    {
        var list = List(("Öl", 1, "tbsp"), ("Wasser", 300, "ml"), ("Reis", 100, "g"), ("Petersilie", 10, "g"),
            ("Karotte", 1, "piece"));

        Assert.Equal(["Karotte", "Petersilie", "Reis", "Öl"], list.Items.Select(i => i.Name));
        Assert.Equal(["Öl"], list.Items.Where(i => i.IsStaple).Select(i => i.Name));
    }

    [Fact]
    public void To_taste_is_an_item_without_an_amount_unless_another_dish_has_one()
    {
        var only = Assert.Single(List(("Öl", 0, "")).Items);
        var both = Assert.Single(List(("Öl", 0, ""), ("Öl", 1, "tbsp")).Items);

        Assert.Equal(("Öl", true), (Text(only), only.IsUsedToTaste));
        Assert.Equal(("Öl 1 tbsp", true), (Text(both), both.IsUsedToTaste));
    }

    [Theory]
    [InlineData(60, "g", "Reis 40 g")]
    [InlineData(100, "g", null)]
    [InlineData(1, "piece", "Reis 100 g")]
    public void Takes_off_what_is_at_home(double value, string unit, string? expected)
    {
        var list = ShoppingList.For([Need("Reis", 100, "g")], Catalogue,
            new Dictionary<string, WeekStock> { ["reis"] = Stock("Reis", value, unit) }, None);

        Assert.Equal(expected, list.Items.Select(Text).SingleOrDefault());
    }

    [Fact]
    public void Takes_what_is_at_home_off_only_once_for_two_units()
    {
        var list = ShoppingList.For([Need("Milch", 100, "ml"), Need("Milch", 100, "g")], Catalogue,
            new Dictionary<string, WeekStock> { ["milch"] = Stock("Milch", 150, "g") }, None);

        Assert.Equal(["Milch 50 g"], list.Items.Select(Text));
    }

    [Fact]
    public void A_staple_of_the_pantry_is_only_listed_if_it_is_low_or_empty()
    {
        var plenty = Stock("Öl", 100, "ml");
        var pack = new Amount(500, Unit.Milliliter);

        Assert.Empty(With(plenty).Items);
        Assert.Equal((true, "Öl 1 tbsp"), (Only(plenty with { IsLow = true }).IsLow, Text(Only(plenty with { IsLow = true }))));
        var empty = With(plenty with { Rest = 0, IsEmpty = true, Pack = pack });
        Assert.Equal("Öl 500 ml", Text(Assert.Single(empty.ToOrder)));
        Assert.Empty(With(plenty with { IsLow = true }).ToOrder);

        static ShoppingItem Only(WeekStock stock) => Assert.Single(With(stock).Items);
        static ShoppingList With(WeekStock stock) => ShoppingList.For([Need("Öl", 1, "tbsp")], Catalogue,
            new Dictionary<string, WeekStock> { ["oel"] = stock }, None);
    }

    [Theory]
    [InlineData("Karotte", 2, "piece", 2, "piece", true)]
    [InlineData("Karotte", 2, "piece", 1, "piece", true)]
    [InlineData("Karotte", 2, "piece", 3, "piece", false)]
    [InlineData("Karotte", 2, "piece", 100, "g", false)]
    [InlineData("Karotte", 2, "tbsp", 20, "ml", true)]
    [InlineData("Öl", 1, "tbsp", 500, "ml", true)]
    [InlineData("Mondkraut", 1, "piece", 1, "piece", true)]
    public void A_tick_holds_until_more_is_needed_but_always_for_a_staple(
        string name, double ticked, string tickedUnit, double needed, string neededUnit, bool holds)
    {
        var before = List((name, ticked, tickedUnit));
        var key = before.Items[0].Key;

        var after = ShoppingList.For([Need(name, needed, neededUnit)], Catalogue,
            NothingAtHome,
            new Dictionary<string, Tick> { [key] = before.TickFor(key, TickState.Bought) });

        Assert.Equal(holds ? TickState.Bought : null, after.Items[0].Tick);
    }

    [Fact]
    public void Only_what_is_on_the_list_can_be_ticked() =>
        Assert.Equal(DomainError.ItemNotOnList,
            Assert.Throws<DomainException>(() => List().TickFor("reis", TickState.HaveIt)).Error);

    private static readonly Dictionary<string, Tick> None = [];
    private static readonly Dictionary<string, WeekStock> NothingAtHome = [];

    private static string Amounts(params (string, double, string)[] needed) =>
        Text(Assert.Single(List(needed).Items)).Split(' ', 2)[1];

    private static string Text(ShoppingItem item) => $"{item.Name} {string.Join(" + ",
        item.Amounts.Select(a => FormattableString.Invariant($"{a.Value:0.##} {a.Unit}")))}".TrimEnd();

    private static ShoppingList List(params (string Name, double Value, string Unit)[] needed) => ShoppingList.For(
        needed.Select(n => Need(n.Name, n.Value, n.Unit)), Catalogue,
        NothingAtHome, None);

    private static WeekStock Stock(string name, double value, string unit) => new(
        Assert.Single(Catalogue.ToBuy(name)!), Unit.Of(unit), (decimal)value, IsEmpty: false, IsLow: false, Pack: null);

    private static ScaledIngredient Need(string name, double value, string unit) =>
        new(name, value == 0 ? null : new Amount((decimal)value, Unit.Of(unit)));

    private static Ingredient Buy(
        string id, string name, Aisle aisle, bool staple = false, string? substitute = null, params string[] aliases) =>
        new(id, name)
        {
            Aliases = aliases, Kind = IngredientKind.Plant, Aisle = aisle, IsStaple = staple,
            Pack = staple ? new Amount(500, Unit.Milliliter) : null, SubstituteId = substitute,
        };
}
