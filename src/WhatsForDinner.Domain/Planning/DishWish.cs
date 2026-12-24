using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>What one dish of the week should be. The mix is a list of them, the same one may occur twice.</summary>
public enum DishWish
{
    Meat,
    Fish,
    Vegetarian,
}

public static class DishWishes
{
    /// <summary>A copy of a mix that can be planned with.</summary>
    public static IReadOnlyList<DishWish> Checked(IReadOnlyList<DishWish> mix)
    {
        if (mix.Count > HouseholdSettings.MaxDishesPerWeek) throw new DomainException(DomainError.MixTooLong);
        if (!mix.All(Enum.IsDefined)) throw new DomainException(DomainError.DishWishUnknown);
        return [.. mix];
    }

    /// <summary>Stored data may hold wishes that no longer exist.</summary>
    public static List<DishWish> Known(IEnumerable<DishWish> stored) => [.. stored.Where(Enum.IsDefined)];

    public static bool IsMetBy(this DishWish wish, RecipeContent recipe, IngredientCatalogue catalogue) => wish switch
    {
        DishWish.Meat => MainIngredient.Of(recipe, catalogue)?.Kind is IngredientKind.Meat,
        DishWish.Fish => MainIngredient.Of(recipe, catalogue)?.Kind is IngredientKind.Fish,
        DishWish.Vegetarian => catalogue.Suits(recipe, Diet.Vegetarian),
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };
}
