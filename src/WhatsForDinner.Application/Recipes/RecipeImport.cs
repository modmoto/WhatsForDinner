using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

public sealed record ImportedRecipe(Guid Id, bool IsChanged);

/// <summary>Stores a recipe of the source with its files; shared by the menu and the archive sync.</summary>
public sealed class RecipeImport(IRecipeSource source, IRecipeRepository recipes, IRecipeFiles files, RecipePdfs pdfs)
{
    /// <summary>Created is called as soon as a new recipe is stored, even if its downloads fail then.</summary>
    public async Task<ImportedRecipe> StoreAsync(SourceRecipe page, Action created, CancellationToken ct = default)
    {
        var stored = await recipes.FindBySourceAsync(page.RecipeId, ct);
        if (stored is not null && page.Content.HasLost(stored.Recipe.Content))
            throw new InvalidDataException($"The page has less than what is stored: {page.RecipeId}");

        // a newer parser may read names differently, that is no new dish
        if (stored is not null && stored.ParserVersion == source.ParserVersion
            && !Dish.HasSameIngredients(stored.Recipe.Content, page.Content))
        {
            await recipes.SaveAsync(stored with { Recipe = stored.Recipe.AsReplaced() }, ct);
            stored = null;
        }

        var recipe = stored?.Recipe;
        if (recipe is null)
        {
            // stored before the downloads, so the files belong to the same recipe if one of them fails
            recipe = Recipe.Create(new HelloFreshSource(page.RecipeId), page.Content.WithFilesOnly(new HashSet<string>()));
            await recipes.SaveAsync(new SyncedRecipe(recipe, null, []), ct);
            created();
        }

        var there = await DownloadAsync(recipe.Id, page, stored, ct);
        recipe.Change(page.Content.WithFilesOnly(there.Select(f => f.Name).ToHashSet()));
        var changed = await recipes.SaveAsync(new SyncedRecipe(recipe, page.UpdatedAt, there, source.ParserVersion), ct);
        await pdfs.BuildAsync(recipe, ct);
        return new ImportedRecipe(recipe.Id, changed && stored is not null);
    }

    /// <summary>Loads what is new, changed or gone, and returns the files that are there afterwards.</summary>
    private async Task<IReadOnlyList<SourceFile>> DownloadAsync(
        Guid recipeId, SourceRecipe page, SyncedRecipe? stored, CancellationToken ct)
    {
        var there = new List<SourceFile>();
        foreach (var file in page.Files)
        {
            var folder = RecipeFolders.Of(recipeId, file.Name);
            // a shared picture may be there from another recipe
            var unchanged = folder != recipeId
                || (stored is not null && stored.UpdatedAt == page.UpdatedAt && stored.Files.Contains(file));
            if (!unchanged || !await files.ExistsAsync(folder, file.Name, ct))
            {
                await using var content = await source.OpenFileAsync(file.Url, ct);
                if (content is not null) await files.SaveAsync(folder, file.Name, content, ct);
            }

            if (await files.ExistsAsync(folder, file.Name, ct)) there.Add(file);
        }

        return there;
    }
}
