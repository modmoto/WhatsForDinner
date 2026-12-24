using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>A recipe with what the sync needs to notice changes: the source's update time and where the files are from.</summary>
public sealed record SyncedRecipe(Recipe Recipe, DateTimeOffset? UpdatedAt, IReadOnlyList<SourceFile> Files);

public interface IRecipeRepository
{
    Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default);

    Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default);

    /// <summary>False: exactly this was stored already.</summary>
    Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default);
}
