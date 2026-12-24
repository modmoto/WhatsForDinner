using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Hidden: how many more the menu has that the diet profile does not allow.</summary>
public sealed record WeekRecipes(IsoWeek Week, IReadOnlyList<Recipe> Recipes, int Hidden);

/// <summary>The recipes of this week's menu the diet profile allows, in the menu's order and each once.</summary>
public sealed class GetWeekRecipes(IWeekMenuRepository menus, IRecipeRepository recipes,
    IIngredientRepository ingredients, GetHousehold households, IClock clock)
{
    public async Task<WeekRecipes> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var week = IsoWeek.Of(clock.Now);
        var entries = (await menus.FindAsync(week, ct))?.Entries ?? [];
        // dishes not read yet have no recipe, and several can lead to the same one
        Guid[] ids = [.. entries.Select(e => e.RecipeId).OfType<Guid>().Distinct()];
        var found = (await recipes.ListAsync(ids, ct)).Where(r => r.IsVisibleTo(householdId)).ToDictionary(r => r.Id);
        var profile = (await households.ExecuteAsync(householdId, ct)).DietProfile;
        var catalogue = await ingredients.LoadAsync(ct);
        Recipe[] allowed =
        [
            .. ids.Where(found.ContainsKey).Select(id => found[id]).Where(r => profile.Allows(r.Content, catalogue)),
        ];
        return new WeekRecipes(week, allowed, found.Count - allowed.Length);
    }
}

/// <summary>Hidden: how many more favorites the diet profile does not allow.</summary>
public sealed record FavoriteRecipes(IReadOnlyList<Recipe> Recipes, int Hidden);

/// <summary>By name.</summary>
public sealed class GetFavoriteRecipes(IRecipeRecordRepository records, IRecipeRepository recipes,
    IIngredientRepository ingredients, GetHousehold households)
{
    public async Task<FavoriteRecipes> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        Guid[] ids = [.. (await records.ListAsync(householdId, ct)).Where(r => r.IsFavorite).Select(r => r.RecipeId)];
        var found = (await recipes.ListAsync(ids, ct)).Where(r => r.IsVisibleTo(householdId)).ToList();
        var profile = (await households.ExecuteAsync(householdId, ct)).DietProfile;
        var catalogue = await ingredients.LoadAsync(ct);
        Recipe[] allowed =
        [
            .. found.Where(r => profile.Allows(r.Content, catalogue))
                .OrderBy(r => r.Content.Name, StringComparer.OrdinalIgnoreCase),
        ];
        return new FavoriteRecipes(allowed, found.Count - allowed.Length);
    }
}

/// <summary>
/// One amount per serving choice; null: to taste. IsAtHome null: it cannot be ticked off, see
/// <see cref="Domain.Pantry.HouseholdPantry.HasSome"/>.
/// </summary>
public sealed record IngredientAmounts(string Name, IReadOnlyList<Amount?> Amounts, bool? IsAtHome);

/// <summary>
/// Servings: the ones asked for, else what the household cooks for by default, always one of the choices. Allergens include those of the
/// catalogue.
/// </summary>
public sealed record RecipeView(
    Recipe Recipe, RecipeAllergens? Allergens, int Servings, IReadOnlyList<int> ServingChoices,
    IReadOnlyList<IngredientAmounts> Ingredients);

public sealed class GetRecipe(IRecipeRepository recipes, LoadPantry load, GetHousehold households)
{
    private static readonly int[] UsualServings = [2, 3, 4];

    /// <summary>Null: there is no such recipe for this household.</summary>
    public async Task<RecipeView?> ExecuteAsync(
        Guid householdId, Guid recipeId, int? wanted = null, CancellationToken ct = default)
    {
        if ((await recipes.FindAsync(recipeId, ct))?.Recipe is not { } recipe || !recipe.IsVisibleTo(householdId))
            return null;

        var servings = wanted is >= 1 and <= HouseholdSettings.MaxServings
            ? wanted.Value
            : (await households.ExecuteAsync(householdId, ct)).Settings.DefaultServings;
        int[] choices = [.. UsualServings.Append(servings).Distinct().Order()];
        var scaled = choices.Select(recipe.IngredientsFor).ToArray();
        var pantry = await load.ExecuteAsync(householdId, ct);
        var allergens = pantry.Catalogue.AllergensOf(recipe.Content);
        return new RecipeView(recipe, allergens, servings, choices,
        [
            .. recipe.Content.Ingredients.Select((ingredient, i) =>
                new IngredientAmounts(ingredient.Name, [.. scaled.Select(s => s[i].Amount)],
                    pantry.HasSome(scaled[0][i]))),
        ]);
    }
}
