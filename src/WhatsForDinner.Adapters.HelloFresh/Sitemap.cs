using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.HelloFresh;

internal static partial class Sitemap
{
    private static readonly XNamespace Space = "http://www.sitemaps.org/schemas/sitemap/0.9";

    [GeneratedRegex("-([0-9a-f]{24})$")]
    private static partial Regex Id();

    public static IReadOnlyList<ArchiveRecipe> Parse(string xml)
    {
        var recipes = XDocument.Parse(xml).Root?.Elements(Space + "url")
            .Select(url => (Page: url.Element(Space + "loc")?.Value.Trim(), Changed: url.Element(Space + "lastmod")?.Value))
            .Select(url => Uri.TryCreate(url.Page, UriKind.Absolute, out var page) && HelloFreshRecipeSource.IsHelloFresh(page)
                // the market's pages hold no recipe data
                && page.AbsolutePath.StartsWith("/recipes/") && !page.AbsolutePath.StartsWith("/recipes/market/")
                    ? new ArchiveRecipe(page, IdOf(page), Date(url.Changed), CreatedOf(IdOf(page)))
                    : null)
            .OfType<ArchiveRecipe>()
            .DistinctBy(r => r.Page)
            .ToList();
        return recipes is { Count: > 0 } ? recipes : throw new InvalidDataException("The sitemap has an unknown format.");
    }

    private static string? IdOf(Uri page) => Id().Match(page.AbsolutePath) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>The ids start with the second they were made in.</summary>
    private static DateTimeOffset? CreatedOf(string? id) =>
        id is null ? null : DateTimeOffset.FromUnixTimeSeconds(Convert.ToUInt32(id[..8], 16));

    private static DateTimeOffset? Date(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;
}
