using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Edeka;

/// <summary>The search of the online shop an Edeka merchant runs.</summary>
public sealed partial class EdekaPriceSource : IPriceSource
{
    private readonly HttpClient _http;
    private readonly Uri _site;

    public EdekaPriceSource(HttpMessageHandler handler, Uri site)
    {
        _site = site;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WhatsForDinner/1.0");
    }

    public Shop Shop => Shop.Edeka;

    public async Task<IReadOnlyList<ShopProduct>> SearchAsync(string term, CancellationToken ct = default)
    {
        var url = new Uri(_site, $"/index.php?cl=search&searchparam={Uri.EscapeDataString(term)}");
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(ct));
    }

    internal static IReadOnlyList<ShopProduct> Parse(string page)
    {
        List<ShopProduct> products = [];
        foreach (var box in page.Split("class=\"product-box ").Skip(1))
        {
            var name = Picture().Match(box);
            var price = Price().Match(box);
            if (!name.Success || !price.Success) continue;
            var euros = decimal.Parse(price.Groups[1].Value.Replace(".", "").Replace(',', '.'),
                CultureInfo.InvariantCulture);
            if (euros <= 0) continue;
            var product = ShopProduct.Of(WebUtility.HtmlDecode(name.Groups[1].Value).Trim(), euros,
                AisleOf(Link().Match(box).Groups[1].Value));
            products.Add(product.Pack is null ? product with { Pack = PortionOf(euros, box) } : product);
        }

        return products;
    }

    /// <summary>Loose and counter goods name no size: the price per kg or l tells what the price buys.</summary>
    private static Amount? PortionOf(decimal price, string box)
    {
        var perUnit = PerUnit().Match(Tags().Replace(box, ""));
        if (!perUnit.Success) return null;
        var content = Math.Round(price * 1000 /
            decimal.Parse(perUnit.Groups[1].Value.Replace(".", "").Replace(',', '.'), CultureInfo.InvariantCulture));
        return content > 0 ? new Amount(content, perUnit.Groups[2].Value == "kg" ? Unit.Gram : Unit.Milliliter) : null;
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex("([0-9.]+,[0-9]{2})\\s*€/\\s*(kg|l)\\b")]
    private static partial Regex PerUnit();

    // the path of the product page holds the shop's categories; the more specific ones first
    private static readonly (string Part, Aisle Aisle)[] Categories =
    [
        ("Drogerie", Aisle.NotBought), ("Tiefkuehl", Aisle.Frozen), ("Getraenke", Aisle.Drinks),
        ("Suesswaren", Aisle.Snacks), ("Obst-Gemuese", Aisle.Produce), ("Fisch-Meeresfruechte", Aisle.Fish),
        ("/Fisch", Aisle.Fish), ("Eier-Kaese", Aisle.Dairy), ("/Kaese", Aisle.Dairy), ("Fleisch", Aisle.Meat),
        ("Wurst", Aisle.Meat), ("Kuehlprodukte", Aisle.Chilled), ("Gewuerze/Gewuerze", Aisle.Spices),
        ("Sossen", Aisle.SaucesAndOils), ("Konserven", Aisle.CansAndJars), ("Brot-Gebaeck", Aisle.Bakery),
        ("Backzutaten", Aisle.Baking), ("Nudeln", Aisle.PastaAndGrains), ("Reis", Aisle.PastaAndGrains),
        ("Aufstrich", Aisle.Spreads),
    ];

    private static Aisle? AisleOf(string path)
    {
        // offers are filed under "Angebote" with the same categories below
        var categories = path.Replace("Angebote/", "").Replace("Sossen-Oele-Gewuerze/Gewuerze", "Gewuerze/Gewuerze");
        foreach (var (part, aisle) in Categories)
            if (categories.Contains(part, StringComparison.Ordinal)) return aisle;
        return null;
    }

    [GeneratedRegex("href=\"https?://[^/\"]+/([^\"?]+)\\.html")]
    private static partial Regex Link();

    [GeneratedRegex("<img[^>]+alt=\"([^\"]+)\"[^>]+class=\"img-fluid\"")]
    private static partial Regex Picture();

    [GeneratedRegex("class=\"pricewrap\">.*?<span[^>]*>\\s*([0-9.]+,[0-9]{2})\\s*€", RegexOptions.Singleline)]
    private static partial Regex Price();
}
