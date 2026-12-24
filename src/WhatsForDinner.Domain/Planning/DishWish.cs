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
    ReducedCalories,
}

public static class DishWishes
{
    /// <summary>Per serving; HelloFresh draws the line for its reduced-calorie dishes about there too.</summary>
    public const int MostReducedCalories = 650;

    /// <summary>A copy of a mix that can be planned with.</summary>
    public static IReadOnlyList<DishWish> Checked(IReadOnlyList<DishWish> mix)
    {
        if (mix.Count > HouseholdSettings.MaxDishesPerWeek) throw new DomainException(DomainError.MixTooLong);
        if (!mix.All(Enum.IsDefined)) throw new DomainException(DomainError.DishWishUnknown);
        return [.. mix];
    }

    public static bool IsMetBy(this DishWish wish, RecipeContent recipe, IngredientCatalogue catalogue) => wish switch
    {
        DishWish.Meat => MainIngredient.Of(recipe, catalogue)?.Kind is IngredientKind.Meat,
        DishWish.Fish => MainIngredient.Of(recipe, catalogue)?.Kind is IngredientKind.Fish,
        DishWish.Vegetarian => catalogue.Suits(recipe, Diet.Vegetarian),
        DishWish.ReducedCalories => recipe.CaloriesPerServing <= MostReducedCalories,
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };
}
