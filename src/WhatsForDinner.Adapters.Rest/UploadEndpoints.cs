using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Rest;

/// <summary>Lets a sync on another machine store the files here. Its key replaces a sign-in.</summary>
internal static class UploadEndpoints
{
    public static void MapUpload(this IEndpointRouteBuilder app, UploadOptions options)
    {
        if (!options.HasKey) return;
        var key = Encoding.UTF8.GetBytes(options.Key);

        var upload = app.MapGroup(UploadOptions.Route).AddEndpointFilter(async (context, next) =>
            CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(context.HttpContext.Request.Headers[UploadOptions.KeyHeader].ToString()), key)
                ? await next(context)
                : Results.StatusCode(StatusCodes.Status403Forbidden));

        upload.MapPut("/recipes/{recipeId:guid}/{name}",
            async (Guid recipeId, string name, HttpRequest request, IRecipeFiles files, CancellationToken ct) =>
            {
                try { await files.SaveAsync(recipeId, name, request.Body, ct); }
                catch (ArgumentException) { return Results.BadRequest(); }
                return Results.NoContent();
            });
        upload.MapMethods("/recipes/{recipeId:guid}/{name}", [HttpMethods.Head],
            async (Guid recipeId, string name, IRecipeFiles files, CancellationToken ct) =>
                await files.ExistsAsync(recipeId, name, ct) ? Results.Ok() : Results.NotFound());
        upload.MapGet("/recipes/{recipeId:guid}/{name}",
            async (Guid recipeId, string name, IRecipeFiles files, CancellationToken ct) =>
                await files.OpenReadAsync(recipeId, name, ct) is { } file ? Results.Stream(file) : Results.NotFound());
        upload.MapDelete("/recipes/{recipeId:guid}/{name}",
            async (Guid recipeId, string name, IRecipeFiles files, CancellationToken ct) =>
            {
                await files.DeleteAsync(recipeId, name, ct);
                return Results.NoContent();
            });
        upload.MapDelete("/recipes/{recipeId:guid}",
            async (Guid recipeId, IRecipeFiles files, CancellationToken ct) =>
            {
                await files.DeleteAllAsync(recipeId, ct);
                return Results.NoContent();
            });
        upload.MapGet("/free", (IRecipeFiles files) => files.FreeBytes().ToString(CultureInfo.InvariantCulture));
    }
}
