using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>A recipe with what the sync needs to notice changes: the source's update time and where the files are from.</summary>
public sealed record SyncedRecipe(Recipe Recipe, DateTimeOffset? UpdatedAt, IReadOnlyList<SourceFile> Files);

/// <summary>A name as the source writes it, and how many recipes use it.</summary>
public sealed record IngredientName(string Name, int Recipes);

public interface IRecipeRepository
{
    Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default);

    /// <summary>Those that exist, in no order.</summary>
    Task<IReadOnlyList<Recipe>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default);

    /// <summary>False: exactly this was stored already.</summary>
    Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default);

    /// <summary>All different ingredient names of all recipes, in no order.</summary>
    Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default);
}
