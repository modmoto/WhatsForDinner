using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class IngredientPictureLinks
{
    /// <summary>Signed links by id of the ingredient.</summary>
    public static async Task<Func<string?, string?>> ByIdAsync(
        this GetIngredientPictures pictures, RecipeFileLinks links, CancellationToken ct) =>
        Linked((await pictures.ExecuteAsync(ct)).ById, links);

    public static Func<string?, string?> Linked(IReadOnlyDictionary<string, string> files, RecipeFileLinks links) =>
        key => key is not null && files.TryGetValue(key, out var file)
            ? links.UrlFor(RecipeFolders.Ingredients, file)
            : null;
}
