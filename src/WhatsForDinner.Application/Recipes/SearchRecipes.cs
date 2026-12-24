using System.Globalization;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Total: all results, Recipes holds one page of them. Hidden: how many more the diet profile does not allow.</summary>
public sealed record FoundRecipes(IReadOnlyList<Recipe> Recipes, int Total, int Hidden, bool HasMore);

public sealed record CategoryCount(string Name, int Recipes);

/// <summary>The ones with the most recipes first.</summary>
public sealed record RecipeCategories(IReadOnlyList<CategoryCount> Categories, IReadOnlyList<CategoryCount> Cuisines);

/// <summary>
/// All recipes the household can see and its diet profile allows, the household's own first of those with the same
/// name. Recipes of the source that cannot be cooked from are left out.
/// </summary>
public sealed class SearchRecipes(RecipeShelf shelf, IRecipeRepository recipes, IIngredientRepository ingredients,
    GetHousehold households)
{
    public const int PageSize = 24;

    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true);

    /// <summary>Pages count from 1.</summary>
    public async Task<FoundRecipes> ExecuteAsync(
        Guid householdId, RecipeSearch search, int page = 1, CancellationToken ct = default)
    {
        var (allowed, hidden) = await LoadAsync(householdId, search, ct);
        var start = (int)Math.Min((long)Math.Max(page - 1, 0) * PageSize, allowed.Count);
        Recipe[] shown =
        [
            .. allowed.OrderByDescending(r => search.IsInName(r.Content))
                .ThenBy(r => r.Content.Name, ByName).ThenBy(r => r.Id)
                .Skip(start).Take(PageSize),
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

    private async Task<(IReadOnlyList<Recipe> Allowed, int Hidden)> LoadAsync(
        Guid householdId, RecipeSearch search, CancellationToken ct)
    {
        var own = await recipes.OwnAsync(householdId, ct);
        var all = own.Concat(await shelf.SourceRecipesAsync(recipes, ct));
        var found = all.Where(r => r.IsVisibleTo(householdId) && search.Finds(r.Content)).ToList();
        var profile = (await households.ExecuteAsync(householdId, ct)).DietProfile;
        var catalogue = await ingredients.LoadAsync(ct);
        List<Recipe> allowed =
        [
            .. found.Where(r => profile.Allows(r.Content, catalogue))
                .DistinctBy(r => r.Content.Name, StringComparer.OrdinalIgnoreCase),
        ];
        var names = found.Select(r => r.Content.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return (allowed, names - allowed.Count);
    }
}
