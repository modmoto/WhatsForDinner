using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>A dish of a weekly menu and the address of its recipe.</summary>
public sealed record MenuDish(string RecipeId, string Name, Uri Page, bool IsNew = false);

/// <summary>A file to download, and the name the recipe's content knows it by.</summary>
public sealed record SourceFile(string Name, Uri Url);

/// <summary>
/// The source may answer a dish's address with another version of the dish; then the id differs from the one in
/// the menu. Without an update time the source does not say when the recipe changed.
/// </summary>
public sealed record SourceRecipe(
    string RecipeId, RecipeContent Content, IReadOnlyList<SourceFile> Files, DateTimeOffset? UpdatedAt);

/// <summary>A recipe of the source's list of all recipes. RecipeId null: the address does not tell it.</summary>
public sealed record ArchiveRecipe(
    Uri Page, string? RecipeId, DateTimeOffset? ChangedAt, DateTimeOffset? CreatedAt = null);

/// <summary>The source does not want to be asked (any more). Whoever gets this stops.</summary>
public sealed class SourceRefusedException(string message) : Exception(message);

/// <summary>Where synced recipes come from. Requests are slowed down, so every call can take a while.</summary>
public interface IRecipeSource
{
    /// <summary>Goes up when pages are read differently; recipes read before are then read again.</summary>
    int ParserVersion { get; }

    /// <summary>The dishes of an ISO week, empty if the source has no menu for it.</summary>
    Task<IReadOnlyList<MenuDish>> FetchMenuAsync(int year, int week, CancellationToken ct = default);

    /// <summary>All recipes the source has, also old ones.</summary>
    Task<IReadOnlyList<ArchiveRecipe>> FetchArchiveAsync(CancellationToken ct = default);

    /// <summary>Null: there is no recipe at this address.</summary>
    Task<SourceRecipe?> FetchRecipeAsync(Uri page, CancellationToken ct = default);

    /// <summary>Null: there is no such file. The caller disposes the stream.</summary>
    Task<Stream?> OpenFileAsync(Uri url, CancellationToken ct = default);
}
