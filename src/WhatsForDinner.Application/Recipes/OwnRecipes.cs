using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>
/// The recipes a household wrote itself. Every method works on those of the given household only; false or null:
/// it has no such recipe.
/// </summary>
public sealed class OwnRecipes(IRecipeRepository recipes, IRecipeFiles files, RecipePdfs pdfs)
{
    public const int MostPerHousehold = 500;

    /// <summary>By name.</summary>
    public async Task<IReadOnlyList<Recipe>> ListAsync(Guid householdId, CancellationToken ct = default) =>
        [.. (await recipes.OwnAsync(householdId, ct)).OrderBy(r => r.Content.Name, StringComparer.OrdinalIgnoreCase)];

    public async Task<Recipe?> FindAsync(Guid householdId, Guid recipeId, CancellationToken ct = default) =>
        (await recipes.FindAsync(recipeId, ct))?.Recipe is { Source: HouseholdSource own } recipe
        && own.HouseholdId == householdId
            ? recipe
            : null;

    public async Task<Guid> CreateAsync(Guid householdId, OwnRecipeDraft draft, CancellationToken ct = default)
    {
        var content = draft.ToContent(null);
        if ((await recipes.OwnAsync(householdId, ct)).Count >= MostPerHousehold)
            throw new DomainException(DomainError.TooManyRecipes);
        var recipe = Recipe.Create(new HouseholdSource(householdId), content);
        await SaveAsync(recipe, ct);
        return recipe.Id;
    }

    public async Task<bool> ChangeAsync(
        Guid householdId, Guid recipeId, OwnRecipeDraft draft, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is not { } recipe) return false;
        recipe.Change(draft.ToContent(recipe.Content.Picture));
        await SaveAsync(recipe, ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid recipeId, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is null) return false;
        await recipes.DeleteAsync(recipeId, ct);
        await files.DeleteAllAsync(recipeId, ct);
        return true;
    }

    /// <summary>Replaces the photo. Every photo gets a new name, so no browser shows an old one from its cache.</summary>
    public async Task<bool> SavePhotoAsync(
        Guid householdId, Guid recipeId, Stream photo, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is not { } recipe) return false;
        using var content = await ReadAsync(photo, ct);
        var name = $"photo-{Guid.NewGuid():N}.{Photo.ExtensionOf(content.GetBuffer().AsSpan(0, (int)content.Length))}";
        var old = recipe.Content.Picture;

        await files.SaveAsync(recipeId, name, content, ct);
        recipe.Change(OwnRecipeDraft.Of(recipe.Content).ToContent(name));
        await SaveAsync(recipe, ct);
        if (old is not null) await files.DeleteAsync(recipeId, old, ct);
        return true;
    }

    /// <summary>Stops as soon as it is too large, whatever the sender said about the size.</summary>
    private static async Task<MemoryStream> ReadAsync(Stream photo, CancellationToken ct)
    {
        var content = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await photo.ReadAsync(buffer, ct)) > 0)
        {
            if (content.Length + read > Photo.MaxBytes) throw new DomainException(DomainError.PhotoTooLarge);
            content.Write(buffer, 0, read);
        }

        content.Position = 0;
        return content;
    }

    private async Task SaveAsync(Recipe recipe, CancellationToken ct)
    {
        await recipes.SaveAsync(new SyncedRecipe(recipe, null, []), ct);
        await pdfs.BuildAsync(recipe, ct);
    }
}
