using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class RecipeFileEndpoints
{
    private const string Route = "/api/files/recipes";

    /// <summary>The link for an img or a PDF link. Only for a user who may see the recipe.</summary>
    public static string UrlFor(this RecipeFileLinks links, Guid recipeId, string name)
    {
        var ticket = links.Sign(recipeId, name);
        return $"{Route}/{recipeId}/{Uri.EscapeDataString(name)}?expires={ticket.Expires}&signature={ticket.Signature}";
    }

    public static void MapRecipeFiles(this IEndpointRouteBuilder app) =>
        // anonymous: the signature replaces the access token, which a browser does not send for a file
        app.MapGet(Route + "/{recipeId:guid}/{name}", async (Guid recipeId, string name, long expires,
            string signature, RecipeFileLinks links, IRecipeFiles files, HttpContext context, CancellationToken ct) =>
        {
            if (!links.IsValid(recipeId, name, expires, signature)) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (await files.OpenReadAsync(recipeId, name, ct) is not { } file) return Results.NotFound();

            context.Response.Headers.CacheControl = "private, max-age=3600";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(file, ContentType(name), enableRangeProcessing: true);
        });

    private static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".pdf" => "application/pdf",
        _ => "application/octet-stream",
    };
}
