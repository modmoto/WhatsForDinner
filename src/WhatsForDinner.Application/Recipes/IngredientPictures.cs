using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>
/// Files in the shared folder. ByName: of an ingredient as recipes call it, so green and red pepper differ. ById: one per
/// ingredient of the catalogue.
/// </summary>
public sealed record IngredientPictureFiles(
    IReadOnlyDictionary<string, string> ByName, IReadOnlyDictionary<string, string> ById);

/// <summary>Kept as long as the recipes it was made from.</summary>
public sealed class IngredientPictureCache
{
    internal (object? From, IngredientPictureFiles Files)? Last { get; set; }
}

/// <summary>
/// The picture most recipes show. For an ingredient of the catalogue those count first that call it by its own name.
/// </summary>
public sealed class GetIngredientPictures(
    RecipeShelf shelf, IRecipeRepository recipes, IIngredientRepository ingredients, IngredientPictureCache cache)
{
    public async Task<IngredientPictureFiles> ExecuteAsync(CancellationToken ct = default)
    {
        var source = await shelf.SourceRecipesAsync(recipes, ct);
        if (cache.Last is { } last && ReferenceEquals(last.From, source)) return last.Files;

        var catalogue = await ingredients.LoadAsync(ct);
        var shown = source.SelectMany(r => r.Content.Ingredients).Where(i => i.Picture is not null)
            .Select(i => (i.Name, Picture: i.Picture!)).ToList();
        var byName = shown.GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => MostUsed(g.Select(i => i.Picture)), StringComparer.OrdinalIgnoreCase);
        var byId = shown
            .SelectMany(i => catalogue.Match(i.Name) is { IsComplete: true, Ingredients: [var one] }
                // also for what is bought instead
                ? new[] { one, catalogue.ToBuy(one) }.Distinct()
                    .Select(x => (x.Id, i.Picture, IsOwnName: x.Name.Equals(i.Name, StringComparison.OrdinalIgnoreCase)))
                : [])
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => MostUsed(
                (g.Any(x => x.IsOwnName) ? g.Where(x => x.IsOwnName) : g).Select(x => x.Picture)));

        var files = new IngredientPictureFiles(byName, byId);
        cache.Last = (source, files);
        return files;
    }

    private static string MostUsed(IEnumerable<string> pictures) =>
        pictures.CountBy(p => p).MaxBy(c => c.Value).Key;
}
