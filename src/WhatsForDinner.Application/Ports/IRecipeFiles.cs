namespace WhatsForDinner.Application.Ports;

/// <summary>Pictures and PDF cards, one folder per recipe. A name is a plain file name without a path.</summary>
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
