using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Web.Services;

/// <summary>The sorting of recipe cards as chosen in the address.</summary>
public static class RecipeSorting
{
    public static readonly (string? Code, string Text)[] Choices =
        [(null, "Standard"), ("athome", "Zutaten daheim"), ("time", "Schnellste"), ("calories", "Wenig Kalorien")];

    public static IEnumerable<RecipeCardDto> Having(this IEnumerable<RecipeCardDto> recipes, string? ingredients)
    {
        var wanted = IngredientFilter.Parse(ingredients);
        return recipes.Where(r => IngredientFilter.Matches(wanted, r.FilterKeys ?? []));
    }

    public static IReadOnlyList<RecipeCardDto> Sorted(this IEnumerable<RecipeCardDto> recipes, string? sort) =>
    [
        .. recipes.OrderedBy(RecipeOrders.Parse(sort), r => r.Minutes, r => r.Calories,
            r => new(r.IngredientsAtHome, r.IngredientsCounted)),
    ];
}
