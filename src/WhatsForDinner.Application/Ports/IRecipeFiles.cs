namespace WhatsForDinner.Application.Ports;

/// <summary>Pictures and PDFs, one folder per recipe. A name is a plain file name without a path.</summary>
public interface IRecipeFiles
{
    /// <summary>Replaces an existing file. A file is either stored completely or not at all.</summary>
    Task SaveAsync(Guid recipeId, string name, Stream content, CancellationToken ct = default);

    Task<bool> ExistsAsync(Guid recipeId, string name, CancellationToken ct = default);

    /// <summary>Null: there is no such file. The caller disposes the stream.</summary>
    Task<Stream?> OpenReadAsync(Guid recipeId, string name, CancellationToken ct = default);

    Task DeleteAsync(Guid recipeId, string name, CancellationToken ct = default);

    /// <summary>All files of the recipe.</summary>
    Task DeleteAllAsync(Guid recipeId, CancellationToken ct = default);

    /// <summary>What is left on the disk that holds the files.</summary>
    long FreeBytes();
}

/// <summary>A picture of an ingredient is the same in every recipe, so it is stored only once.</summary>
public static class RecipeFolders
{
    private static readonly Guid Ingredients = new("00000000-0000-0000-0000-000000000001");

    public static Guid Of(Guid recipeId, string name) =>
        name.StartsWith("ingredient-", StringComparison.Ordinal) ? Ingredients : recipeId;
}
