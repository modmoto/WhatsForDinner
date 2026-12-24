using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Thousands of recipes of the source, kept for a few minutes so browsing does not load them every time.</summary>
public sealed class RecipeShelf(IClock clock)
{
    public static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim _turn = new(1, 1);
    private IReadOnlyList<Recipe> _recipes = [];
    private DateTimeOffset _until;

    public async Task<IReadOnlyList<Recipe>> SourceRecipesAsync(IRecipeRepository recipes, CancellationToken ct = default)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (clock.Now < _until) return _recipes;
            _recipes = await recipes.BrowsableAsync(ct);
            // an empty result is asked for again, the first sync may just be running
            _until = _recipes.Count > 0 ? clock.Now + KeptFor : default;
            return _recipes;
        }
        finally
        {
            _turn.Release();
        }
    }
}
