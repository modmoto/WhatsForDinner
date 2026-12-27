using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Kept as long as the recipes it was made from.</summary>
public sealed class IngredientPictureCache
{
    internal (object? From, IReadOnlyDictionary<string, string> ById) Last { get; set; }
}

/// <summary>A picture per ingredient of the catalogue: the one most recipes show for it. In the shared folder.</summary>
public sealed class GetIngredientPictures(
    RecipeShelf shelf, IRecipeRepository recipes, IIngredientRepository ingredients, IngredientPictureCache cache)
{
    public async Task<IReadOnlyDictionary<string, string>> ExecuteAsync(CancellationToken ct = default)
    {
        var source = await shelf.SourceRecipesAsync(recipes, ct);
        var last = cache.Last;
        if (ReferenceEquals(last.From, source)) return last.ById;

        var catalogue = await ingredients.LoadAsync(ct);
        var named = source.SelectMany(r => r.Content.Ingredients).Where(i => i.Picture is not null)
            .SelectMany(i => catalogue.Match(i.Name) is { IsComplete: true, Ingredients: [var one] }
                // also for what is bought instead
                ? new[] { one, catalogue.ToBuy(one) }.Distinct().Select(x => (x.Id, Picture: i.Picture!))
                : []);
        var byId = named.GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => g.CountBy(x => x.Picture).MaxBy(c => c.Value).Key);
        cache.Last = (source, byId);
        return byId;
    }
}
