using WhatsForDinner.Domain.Pantry;

namespace WhatsForDinner.Domain.Recipes;

public enum RecipeOrder
{
    Standard,
    AtHome,
    Time,
    Calories,
}

public static class RecipeOrders
{
    public static RecipeOrder Parse(string? code) =>
        Enum.TryParse<RecipeOrder>(code, true, out var order) && Enum.IsDefined(order) ? order : RecipeOrder.Standard;

    /// <summary>
    /// The most ingredients at home and then the fewest missing first, or the quickest or lightest first, unknown ones
    /// last. Equal ones keep their order.
    /// </summary>
    public static IEnumerable<T> OrderedBy<T>(this IEnumerable<T> recipes, RecipeOrder order, Func<T, int?> minutes,
        Func<T, int?> calories, Func<T, IngredientsAtHome> atHome) => order switch
    {
        RecipeOrder.AtHome => recipes.Select(r => (Recipe: r, Has: atHome(r)))
            .OrderByDescending(r => r.Has.AtHome).ThenBy(r => r.Has.Total - r.Has.AtHome).Select(r => r.Recipe),
        RecipeOrder.Time => recipes.OrderBy(r => minutes(r) ?? int.MaxValue),
        RecipeOrder.Calories => recipes.OrderBy(r => calories(r) ?? int.MaxValue),
        _ => recipes,
    };
}
