using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class IngredientPictureLinks
{
    /// <summary>Signed links by id of the ingredient.</summary>
    public static async Task<Func<string?, string?>> ByIdAsync(
        this GetIngredientPictures pictures, RecipeFileLinks links, CancellationToken ct)
    {
        var files = await pictures.ExecuteAsync(ct);
        return id => id is not null && files.TryGetValue(id, out var file)
            ? links.UrlFor(RecipeFolders.Ingredients, file)
            : null;
    }
}
