using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>
/// A recipe with what the sync needs to notice changes: the source's update time, where the files are from and which
/// parser version read the page.
/// </summary>
public sealed record SyncedRecipe(
    Recipe Recipe, DateTimeOffset? UpdatedAt, IReadOnlyList<SourceFile> Files, int ParserVersion = 0);

/// <summary>A name as the source writes it, and how many recipes use it.</summary>
public sealed record IngredientName(string Name, int Recipes);

public interface IRecipeRepository
{
    Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default);

    /// <summary>Those that exist, in no order.</summary>
    Task<IReadOnlyList<Recipe>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default);

    /// <summary>Ids of the source's recipes read by a parser older than this.</summary>
    Task<IReadOnlyList<Guid>> OutdatedAsync(int parserVersion, CancellationToken ct = default);

    /// <summary>Ids of all recipes of the source.</summary>
    Task<IReadOnlyList<Guid>> SourceIdsAsync(CancellationToken ct = default);

    /// <summary>All recipes of the source that have ingredients, steps and a picture, without their steps.</summary>
    Task<IReadOnlyList<Recipe>> BrowsableAsync(CancellationToken ct = default);

    /// <summary>All recipes the household wrote itself.</summary>
    Task<IReadOnlyList<Recipe>> OwnAsync(Guid householdId, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>False: exactly this was stored already.</summary>
    Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default);

    /// <summary>
    /// All different ingredient names of the source's recipes, in no order. What households write stays theirs.
    /// </summary>
    Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default);
}
