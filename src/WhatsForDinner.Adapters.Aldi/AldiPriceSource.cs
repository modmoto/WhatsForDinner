using System.Text.Json;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Aldi;

/// <summary>The product search of aldi-sued.de with the prices of one store.</summary>
public sealed class AldiPriceSource(HttpMessageHandler handler, string store) : IPriceSource
{
    private readonly HttpClient _http = Client(handler);

    public Shop Shop => Shop.Aldi;

    public async Task<IReadOnlyList<ShopProduct>> SearchAsync(string term, CancellationToken ct = default)
    {
        var url = "https://api.aldi-sued.de/v3/product-search?currency=EUR&serviceType=walk-in" +
                  $"&servicePoint={Uri.EscapeDataString(store)}&q={Uri.EscapeDataString(term)}&limit=30&offset=0";
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(ct));
    }

    // says who asks; Aldi answers this name with 403 until it allows it
    private static HttpClient Client(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        // http.DefaultRequestHeaders.UserAgent.ParseAdd("WhatsForDinner/1.0");
        return http;
    }

    private static IReadOnlyList<ShopProduct> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        List<ShopProduct> products = [];
        foreach (var product in document.RootElement.GetProperty("data").EnumerateArray())
        {
            var name = Text(product, "name");
            if (name is null || !product.TryGetProperty("price", out var price)
                || price.ValueKind != JsonValueKind.Object
                || !price.TryGetProperty("amountRelevant", out var amount) || !amount.TryGetInt32(out var cents)
                || cents <= 0) continue;
            // the size is in the name, or else next to it
            if (PackSize.In(name) is null && Text(product, "sellingSize") is { } size) name = $"{name} {size}";
            products.Add(ShopProduct.Of(name, cents / 100m, AisleOf(product)));
        }

        return products;
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // the first match counts, so what is not food stands first
    private static readonly (string Part, Aisle Aisle)[] Categories =
    [
        ("Drogerie", Aisle.NotBought), ("Baby", Aisle.NotBought), ("Tier", Aisle.NotBought),
        ("Tiefkühl", Aisle.Frozen), ("Getränke", Aisle.Drinks), ("Süßigkeiten", Aisle.Snacks),
        ("Obst", Aisle.Produce), ("Fisch", Aisle.Meat), ("Milchprodukte", Aisle.Dairy), ("Kühlung", Aisle.Chilled),
        ("Saucen", Aisle.SaucesAndOils), ("Konserven", Aisle.CansAndJars), ("Backwaren", Aisle.Bakery),
        ("Backzutaten", Aisle.Baking), ("Nudeln", Aisle.PastaAndGrains),
    ];

    private static Aisle? AisleOf(JsonElement product)
    {
        if (!product.TryGetProperty("categories", out var categories)) return null;
        foreach (var category in categories.EnumerateArray())
        {
            var name = Text(category, "name") ?? "";
            foreach (var (part, aisle) in Categories)
                if (name.Contains(part, StringComparison.Ordinal)) return aisle;
        }

        return null;
    }
}
