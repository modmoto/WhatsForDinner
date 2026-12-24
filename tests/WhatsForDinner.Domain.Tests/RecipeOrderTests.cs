using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class RecipeOrderTests
{
    private sealed record Card(string Name, int? Minutes, int? Calories, int AtHome, int Total);

    private static readonly Card[] Cards =
        [new("A", null, 700, 2, 10), new("B", 40, null, 5, 12), new("C", 20, 500, 5, 8)];

    [Theory]
    [InlineData(null, "ABC")]
    [InlineData("athome", "CBA")]
    [InlineData("time", "CBA")]
    [InlineData("calories", "CAB")]
    [InlineData("nonsense", "ABC")]
    public void Sorts_as_chosen_with_unknown_values_last(string? code, string expected) =>
        Assert.Equal(expected, string.Concat(Cards
            .OrderedBy(RecipeOrders.Parse(code), c => c.Minutes, c => c.Calories,
                c => new IngredientsAtHome(c.AtHome, c.Total))
            .Select(c => c.Name)));
}
