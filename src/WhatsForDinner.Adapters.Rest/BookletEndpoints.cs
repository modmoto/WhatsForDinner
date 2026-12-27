using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

/// <summary>The PDF of one or two weeks, loaded by a signed link like the files of a recipe.</summary>
internal static class BookletEndpoints
{
    private const string Route = "/api/booklets";

    /// <summary>One link per open week, and one for all of them if there are several.</summary>
    public static IReadOnlyList<BookletDto> LinksFor(
        this RecipeFileLinks links, Guid householdId, IReadOnlyList<IsoWeek> open)
    {
        List<IReadOnlyList<IsoWeek>> choices = [.. open.Select(w => (IReadOnlyList<IsoWeek>)[w])];
        if (open.Count > 1) choices.Add(open);
        return [.. choices.Select(weeks => new BookletDto([.. weeks.Select(w => w.Week)], Url(links, householdId, weeks)))];
    }

    private static string Url(RecipeFileLinks links, Guid householdId, IReadOnlyList<IsoWeek> weeks)
    {
        var path = string.Join(',', weeks.Select(w => $"{w.Year}-{w.Week}"));
        var ticket = links.Sign(householdId, Signed(path));
        return $"{Route}/{householdId}/{path}?expires={ticket.Expires}&signature={ticket.Signature}";
    }

    // never a file name, so a ticket for a file opens no booklet
    private static string Signed(string weeks) => $"booklet:{weeks}";

    public static string PdfUrlFor(this RecipeFileLinks links, Guid householdId, Guid recipeId)
    {
        var ticket = links.Sign(householdId, SignedRecipe(recipeId));
        return $"{Route}/{householdId}/recipes/{recipeId}?expires={ticket.Expires}&signature={ticket.Signature}";
    }

    private static string SignedRecipe(Guid recipeId) => $"recipe:{recipeId}";

    public static void MapBooklets(this IEndpointRouteBuilder app)
    {
        app.MapGet(Route + "/{householdId:guid}/recipes/{recipeId:guid}", async (Guid householdId, Guid recipeId,
            long expires, string signature, RecipeFileLinks links, PrintBooklet print, HttpContext context,
            CancellationToken ct) =>
        {
            if (!links.IsValid(householdId, SignedRecipe(recipeId), expires, signature))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (await print.RecipeAsync(householdId, recipeId, ct) is not { } recipe) return Results.NotFound();

            context.Response.Headers.CacheControl = "private, no-store";
            return Results.File(recipe.Pdf, "application/pdf", $"{recipe.Name}.pdf");
        });

        app.MapGet(Route + "/{householdId:guid}/{weeks}", async (Guid householdId, string weeks, long expires,
            string signature, RecipeFileLinks links, PrintBooklet print, HttpContext context, CancellationToken ct) =>
        {
            if (!links.IsValid(householdId, Signed(weeks), expires, signature))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            List<IsoWeek> asked =
                [.. weeks.Split(',').Select(w => w.Split('-')).Select(p => new IsoWeek(int.Parse(p[0]), int.Parse(p[1])))];
            var pdf = await print.ExecuteAsync(householdId, asked, ct);
            var name = $"Rezepte KW {string.Join(" und ", asked.Select(w => w.Week))}.pdf";
            context.Response.Headers.CacheControl = "private, no-store";
            context.Response.Headers.ContentDisposition = $"inline; filename=\"{name}\"";
            return Results.Bytes(pdf, "application/pdf");
        });
    }
}
