using System.Globalization;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Total: all results, Recipes holds one page of them. Hidden: how many more the diet profile does not allow.</summary>
public sealed record FoundRecipes(IReadOnlyList<Recipe> Recipes, int Total, int Hidden, bool HasMore);

public sealed record CategoryCount(string Name, int Recipes);

/// <summary>The ones with the most recipes first.</summary>
public sealed record RecipeCategories(IReadOnlyList<CategoryCount> Categories, IReadOnlyList<CategoryCount> Cuisines);

/// <summary>
/// All recipes the household can see and its diet profile allows, one of each dish: its own, else the version it rated,
/// marked or blocked, else the newest. Recipes of the source that cannot be cooked from are left out.
/// </summary>
public sealed class SearchRecipes(RecipeShelf shelf, IRecipeRepository recipes, IIngredientRepository ingredients,
    GetHousehold households, LoadPantry load, IRecipeRecordRepository records)
{
    public const int PageSize = 24;

    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true);

    /// <summary>Pages count from 1.</summary>
    public async Task<FoundRecipes> ExecuteAsync(
        Guid householdId, RecipeSearch search, int page = 1, RecipeOrder order = default,
        CancellationToken ct = default)
    {
        var (allowed, hidden) = await LoadAsync(householdId, search, ct);
        var start = (int)Math.Min((long)Math.Max(page - 1, 0) * PageSize, allowed.Count);
        var byName = allowed.OrderByDescending(r => search.IsInName(r.Content))
            .ThenBy(r => r.Content.Name, ByName).ThenBy(r => r.Id);
        var atHome = await AtHomeAsync(householdId, order, ct);
        Recipe[] shown =
        [
            .. byName.OrderedBy(order, r => (int?)r.Content.CookingTime?.TotalMinutes,
                r => r.Content.CaloriesPerServing, atHome).Skip(start).Take(PageSize),
        ];
        return new FoundRecipes(shown, allowed.Count, hidden, start + shown.Length < allowed.Count);
    }

    public async Task<RecipeCategories> CategoriesAsync(Guid householdId, CancellationToken ct = default)
    {
        var (allowed, _) = await LoadAsync(householdId, new RecipeSearch(null, null, null), ct);
        return new RecipeCategories(
            Count(allowed.SelectMany(r => RecipeSearch.CategoriesOf(r.Content))),
            Count(allowed.SelectMany(r => r.Content.Cuisines)));

        static IReadOnlyList<CategoryCount> Count(IEnumerable<string> names) =>
        [
            .. names.CountBy(n => n).Select(n => new CategoryCount(n.Key, n.Value))
                .OrderByDescending(c => c.Recipes).ThenBy(c => c.Name, ByName),
        ];
    }

    /// <summary>The pantry is only loaded to sort by it.</summary>
    private async Task<Func<Recipe, IngredientsAtHome>> AtHomeAsync(
        Guid householdId, RecipeOrder order, CancellationToken ct)
    {
        if (order != RecipeOrder.AtHome) return _ => new IngredientsAtHome(0, 0);
        var pantry = await load.ExecuteAsync(householdId, ct);
        var servings = (await households.ExecuteAsync(householdId, ct)).Settings.DefaultServings;
        return recipe => pantry.AtHomeFor(recipe, servings);
    }

    private async Task<(IReadOnlyList<Recipe> Allowed, int Hidden)> LoadAsync(
        Guid householdId, RecipeSearch search, CancellationToken ct)
    {
        var own = await recipes.OwnAsync(householdId, ct);
        var all = own.Concat(await shelf.SourceRecipesAsync(recipes, ct));
        var catalogue = await ingredients.LoadAsync(ct);
        var found = all.Where(r => r.IsVisibleTo(householdId) && search.Finds(r.Content)
                                   && (search.Ingredients.Count == 0
                                       || IngredientFilter.Matches(search.Ingredients, catalogue.FilterKeys(r.Content))))
            .ToList();
        var profile = (await households.ExecuteAsync(householdId, ct)).DietProfile;
        var judged = (await records.ListAsync(householdId, ct))
            .Where(r => r.Rating is not null || r.IsFavorite || r.IsBlocked).Select(r => r.RecipeId).ToHashSet();
        var preferred = found
            .OrderByDescending(r => r.Source is HouseholdSource)
            .ThenByDescending(r => judged.Contains(r.Id))
            .ThenBy(r => r.Source is HelloFreshSource { IsReplaced: true })
            // the source's ids start with the time they were made
            .ThenByDescending(r => (r.Source as HelloFreshSource)?.RecipeId, StringComparer.Ordinal)
            .ToList();
        var allowed = Dish.OneEach(preferred.Where(r => profile.Allows(r.Content, catalogue)));
        return (allowed, Dish.OneEach(preferred).Count - allowed.Count);
    }
}
