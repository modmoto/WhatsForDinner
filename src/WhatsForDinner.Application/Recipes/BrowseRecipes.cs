using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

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
/// One entry per serving choice. IsUsed false: another ingredient takes its place. Amount null: to taste. IsAtHome null: it cannot be ticked off, see
/// <see cref="Domain.Pantry.HouseholdPantry.HasEnough"/>.
/// </summary>
public sealed record IngredientAmounts(
    string Name, IReadOnlyList<bool> IsUsed, IReadOnlyList<Amount?> Amounts, IReadOnlyList<bool?> IsAtHome, IReadOnlyList<MixPartAmounts> Mix);

/// <summary>A part of a spice mix, IsAtHome per serving choice. Id and IsAtHome null: unknown to the catalogue.</summary>
public sealed record MixPartAmounts(string? Id, string Name, IReadOnlyList<bool?> IsAtHome);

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
        var scaled = choices.Select(recipe.Content.Scaled).ToArray();
        var pantry = await load.ExecuteAsync(householdId, ct);
        var allergens = pantry.Catalogue.AllergensOf(recipe.Content);
        return new RecipeView(recipe, allergens, servings, choices,
        [
            .. recipe.Content.Ingredients.Select((ingredient, i) =>
                new IngredientAmounts(ingredient.Name, [.. scaled.Select(s => s[i] is not null)],
                    [.. scaled.Select(s => s[i]?.Amount)],
                    [.. scaled.Select(s => s[i] is { } used ? pantry.HasEnough(used) : null)],
                    MixOf(pantry, [.. scaled.Select(s => s[i])]))),
        ]);
    }

    private static IReadOnlyList<MixPartAmounts> MixOf(HouseholdPantry pantry, ScaledIngredient?[] perChoice)
    {
        var needs = perChoice.Select(n => n is null ? [] : pantry.Catalogue.Needed(n) ?? []).ToArray();
        return
        [
            .. pantry.Catalogue.Mixture(perChoice.OfType<ScaledIngredient>().FirstOrDefault()?.Name ?? "").Select(part => new MixPartAmounts(
                part.IngredientId, part.Name,
                [
                    .. needs.Select(of => of.FirstOrDefault(n => n.Ingredient.Id == part.IngredientId) is { } need
                        ? pantry.HasPart(need)
                        : (bool?)null),
                ])),
        ];
    }
}

/// <summary>By name, whatever the diet profile says, so each can be unblocked.</summary>
public sealed class GetBlockedRecipes(IRecipeRecordRepository records, IRecipeRepository recipes)
{
    public async Task<IReadOnlyList<Recipe>> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        Guid[] ids = [.. (await records.ListAsync(householdId, ct)).Where(r => r.IsBlocked).Select(r => r.RecipeId)];
        return
        [
            .. (await recipes.ListAsync(ids, ct)).Where(r => r.IsVisibleTo(householdId))
                .OrderBy(r => r.Content.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }
}
