using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Adapters.Tests;

public class ShoppingTextTests
{
    [Fact]
    public void One_line_per_open_item_and_the_staples_under_a_heading() =>
        Assert.Equal("Karotte: 2 Stück + 200 g\nMondkraut\n\nHast du wahrscheinlich:\nÖl: 2,5 EL",
            ShoppingText.For(
                [
                    Item("Karotte", null, new(2, "piece"), new(200, "g")),
                    Item("Reis", "Bought", new AmountDto(200, "g")),
                    Item("Mondkraut", null),
                ],
                [Item("Öl", null, new AmountDto(2.5m, "tbsp")), Item("Salz", "HaveIt")]));

    [Fact]
    public void No_heading_without_open_staples_and_no_gap_without_open_items()
    {
        Assert.Equal("Karotte", ShoppingText.For([Item("Karotte", null)], [Item("Salz", "HaveIt")]));
        Assert.Equal("Hast du wahrscheinlich:\nSalz", ShoppingText.For([], [Item("Salz", null)]));
        Assert.Equal("", ShoppingText.For([], []));
    }

    [Theory]
    [InlineData(1, "pack", "1 Packung")]
    [InlineData(2, "pack", "2 Packungen")]
    [InlineData(1.5, "tsp", "1,5 TL")]
    [InlineData(1000, "ml", "1000 ml")]
    [InlineData(2, "Bund", "2 Bund")]
    public void Amounts_are_german_and_unknown_units_keep_their_name(double value, string unit, string expected) =>
        Assert.Equal(expected, AmountTexts.Of(new AmountDto((decimal)value, unit)));

    private static ShoppingItemDto Item(string name, string? tick, params AmountDto[] amounts) =>
        new(name, name, null, amounts, false, tick);
}
