using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class PantryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly IsoWeek W52 = new(2026, 52), W53 = new(2026, 53), W1 = new(2027, 1);

    private static readonly Ingredient Oil = Buy("oil", Aisle.SaucesAndOils, new(500, Unit.Milliliter), 0.92m);
    private static readonly Ingredient Butter = Buy("butter", Aisle.Dairy, new(250, Unit.Gram), 0.95m);
    private static readonly Ingredient Rice = Buy("rice", Aisle.PastaAndGrains, null, null);

    [Theory]
    [InlineData(500, "ml", 500)]
    [InlineData(1.5, "l", 1500)]
    [InlineData(2, "tbsp", 30)]
    [InlineData(460, "g", 500)]
    [InlineData(2, "piece", 1000)]
    [InlineData(1, "pack", 500)]
    public void Counts_in_the_unit_of_the_usual_pack(double value, string unit, double expected)
    {
        var item = PantryItem.New(Guid.NewGuid(), Oil, Unit.Gram);

        item.Count(Of(value, unit), Oil, Now);

        Assert.Equal((Unit.Milliliter, (decimal)expected), (item.Unit, item.Counted!.Value));
    }

    [Fact]
    public void Without_a_usual_pack_it_counts_as_said()
    {
        Assert.Equal((Unit.Gram, 10_000), Counted(Rice, 10, "kg"));
        Assert.Equal((Unit.Piece, 3), Counted(Rice, 3, "piece"));

        static (Unit, decimal) Counted(Ingredient ingredient, double value, string unit)
        {
            var item = Has(ingredient, value, unit);
            return (item.Unit, item.Counted!.Value);
        }
    }

    [Theory]
    [InlineData(1, "sprig", DomainError.UnitDoesNotFit)]
    [InlineData(1, "Bund", DomainError.UnitDoesNotFit)]
    [InlineData(1000, "kg", DomainError.AmountTooLarge)]
    [InlineData(201, "piece", DomainError.AmountTooLarge)]
    public void Refuses_what_cannot_be_at_home(double value, string unit, DomainError error)
    {
        Assert.Equal(error, Assert.Throws<DomainException>(() => Has(Oil, value, unit)).Error);
        Assert.Equal(DomainError.NotForPantry, Assert.Throws<DomainException>(
            () => PantryItem.New(Guid.NewGuid(), Buy("water", Aisle.NotBought, null, null), Unit.Gram)).Error);
    }

    [Fact]
    public void Dishes_of_a_week_over_take_a_fifth_more_and_planned_ones_only_need_what_they_say()
    {
        var stock = new Stock(Has(Oil, 200, "ml"), Oil, [Needs(W52, Oil, 2, "tbsp"), Needs(W53, Oil, 164, "ml")]);

        Assert.Equal((200, 164), (stock.RestBefore(W52), stock.RestBefore(W53)));
        Assert.Equal(30, stock.NeededIn(W52));
        Assert.False(stock.IsLowIn(W52));
        Assert.False(stock.IsLowIn(W53));
        Assert.Equal(0, stock.RestBefore(W1));
    }

    [Fact]
    public void Converts_spoons_of_what_is_sold_in_grams()
    {
        var stock = new Stock(Has(Butter, 250, "g"), Butter, [Needs(W52, Butter, 2, "tbsp")]);

        Assert.Equal(28.5m, stock.NeededIn(W52));
    }

    [Fact]
    public void To_taste_counts_half_a_teaspoon_for_a_staple_only()
    {
        Assert.Equal(2.5m, new Stock(Has(Oil, 1, "l"), Oil, [new(W52, Oil, null)]).NeededIn(W52));
        Assert.Equal(0, new Stock(Has(Rice, 1, "kg"), Rice, [new(W52, Rice, null)]).NeededIn(W52));
    }

    [Fact]
    public void Asks_when_little_is_left_or_the_plan_needs_more()
    {
        var little = new Stock(Has(Oil, 200, "ml"), Oil, [Needs(W52, Oil, 65, "ml")]);
        Assert.False(little.IsLowIn(W52));
        Assert.True(little.IsLowIn(W53)); // 122 ml are less than a quarter of the bottle

        Assert.True(new Stock(Has(Oil, 200, "ml"), Oil, [Needs(W52, Oil, 201, "ml")]).IsLowIn(W52));
    }

    [Fact]
    public void Little_that_was_just_counted_raises_no_question() =>
        Assert.False(new Stock(Has(Oil, 20, "ml"), Oil, [Needs(W53, Oil, 10, "ml")]).IsLowIn(W52));

    [Fact]
    public void After_a_confirmation_the_question_comes_back_with_the_next_use_only()
    {
        DishNeed[] needs = [Needs(W52, Oil, 50, "ml"), Needs(W53, Oil, 50, "ml"), Needs(W1, Oil, 5, "ml")];
        var item = Has(Oil, 20, "ml");

        item.Confirm(new Stock(item, Oil, needs).EnoughFor([W52, W53]), Now);

        var stock = new Stock(item, Oil, needs);
        Assert.Equal((245, true), (stock.RestBefore(W52), item.Counted!.IsGuess)); // 1.2 x 100 and a quarter of 500
        Assert.Equal([false, false, false, true],
            new[] { W52, W53, W1, new IsoWeek(2027, 2) }.Select(stock.IsLowIn));
    }

    [Fact]
    public void Confirming_never_takes_anything_away()
    {
        var stock = new Stock(Has(Oil, 480, "ml"), Oil, []);

        Assert.Equal(480, stock.EnoughFor([W52]));
    }

    [Fact]
    public void Enough_of_something_without_a_pack_is_what_the_recipes_say()
    {
        var stock = new Stock(PantryItem.New(Guid.NewGuid(), Rice, Unit.Gram), Rice,
            [Needs(W52, Rice, 100, "g"), Needs(W53, Rice, 200, "g")]);

        Assert.Equal(320, stock.EnoughFor([W52, W53]));
        Assert.Equal(100, stock.EnoughFor([W52]));
    }

    [Fact]
    public void A_dish_skipped_later_gives_back_what_it_took()
    {
        var item = Has(Oil, 200, "ml");

        Assert.Equal(140, new Stock(item, Oil, [Needs(W52, Oil, 50, "ml")]).RestBefore(W53));
        Assert.Equal(200, new Stock(item, Oil, []).RestBefore(W53));
    }

    [Fact]
    public void A_new_pack_is_full_even_if_more_was_used_than_there_was()
    {
        var item = Has(Oil, 20, "ml");
        item.Add(W53, 500, Now.AddDays(7));

        var stock = new Stock(item, Oil, [Needs(W52, Oil, 100, "ml"), Needs(W53, Oil, 100, "ml")]);

        Assert.Equal((500, 380), (stock.RestBefore(W53), stock.RestBefore(W1)));
    }

    [Fact]
    public void An_addition_counts_once_per_list_and_can_be_taken_back()
    {
        var item = PantryItem.New(Guid.NewGuid(), Oil, Unit.Milliliter);
        item.Add(W52, 500, Now);
        item.Add(W52, 500, Now);
        Assert.Equal((500, W52), (new Stock(item, Oil, []).RestBefore(W52), item.Since));

        item.TakeBack(W52);
        Assert.True(item.IsUnknown);
        Assert.Null(item.Since);
    }

    [Fact]
    public void Empty_is_what_the_household_says_until_something_is_added()
    {
        var item = Has(Oil, 500, "ml");
        item.Add(W52, 500, Now);
        item.MarkEmpty(Now);
        var stock = new Stock(item, Oil, [Needs(W52, Oil, 600, "ml")]);

        Assert.True(item.IsEmpty);
        Assert.False(stock.IsLowIn(W52)); // nothing to ask
        Assert.Equal(new Amount(1000, Unit.Milliliter), stock.PacksFor(W52));
        Assert.Equal(new Amount(500, Unit.Milliliter), stock.PacksFor(W53));

        item.Add(W52, 500, Now);
        Assert.False(item.IsEmpty);
    }

    [Fact]
    public void Needs_name_what_is_bought_and_leave_out_the_unknown()
    {
        var mix = new Ingredient("mix", "Mix")
            { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, SubstituteId = "rice" };
        var catalogue = new IngredientCatalogue([Oil, Rice, mix]);

        var needs = DishNeed.Of(W52, [new("Mix/oil", new(5, Unit.Gram)), new("moon", null)], catalogue);

        Assert.Equal(["rice", "oil"], needs.Select(n => n.Ingredient.Id));
    }

    private static PantryItem Has(Ingredient ingredient, double value, string unit)
    {
        var item = PantryItem.New(Guid.NewGuid(), ingredient, Unit.Gram);
        item.Count(Of(value, unit), ingredient, Now);
        return item;
    }

    private static DishNeed Needs(IsoWeek week, Ingredient ingredient, double value, string unit) =>
        new(week, ingredient, Of(value, unit));

    private static Amount Of(double value, string unit) => new((decimal)value, Unit.Of(unit));

    private static Ingredient Buy(string id, Aisle aisle, Amount? pack, decimal? density) => new(id, id)
    {
        Kind = IngredientKind.Plant, Aisle = aisle, IsStaple = pack is not null, Pack = pack, GramsPerMilliliter = density,
    };
}
