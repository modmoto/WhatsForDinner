using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Domain.Prices;

/// <summary>What one shop has for an item of a list, by the key of the item.</summary>
public sealed record Offer(Shop Shop, string Key, IReadOnlyList<ShopProduct> Products);

/// <summary>Cost: of as many packs as the item needs.</summary>
public sealed record Quote(Shop Shop, ShopProduct Product, int Packs)
{
    public decimal Cost => Product.Price * Packs;
}

/// <summary>Quotes: one per shop that has it, the cheapest first.</summary>
public sealed record ItemPrice(string Key, string Name, IReadOnlyList<Quote> Quotes);

/// <summary>What the list costs when everything is bought in one shop. Missing: names it has nothing for.</summary>
public sealed record ShopTotal(Shop Shop, decimal Sum, int Priced, IReadOnlyList<string> Missing);

public sealed record PriceComparison(IReadOnlyList<ItemPrice> Items, IReadOnlyList<ShopTotal> Shops)
{
    // the same tolerance as the list: nobody buys a second pack for a few grams
    private const decimal Tolerance = 0.05m;

    /// <summary>Every item at its cheapest shop.</summary>
    public decimal CheapestMix => Items.Sum(i => i.Quotes.Count > 0 ? i.Quotes[0].Cost : 0);

    public static PriceComparison For(IReadOnlyList<ShoppingItem> items, IngredientCatalogue catalogue,
        IReadOnlyList<Offer> offers)
    {
        var byKey = offers.ToLookup(o => o.Key);
        List<ItemPrice> prices =
        [
            .. items.Select(item => new ItemPrice(item.Key, item.Name,
            [
                .. byKey[item.Key].Where(o => o.Products.Count > 0)
                    .Select(o => o.Products
                        .Select(p => new Quote(o.Shop, p, PacksOf(p, item, catalogue.Find(item.Key))))
                        .MinBy(q => q.Cost)!)
                    .OrderBy(q => q.Cost).ThenBy(q => q.Shop),
            ])),
        ];
        List<ShopTotal> totals =
        [
            .. offers.Select(o => o.Shop).Distinct().Order().Select(shop =>
            {
                List<Quote> found = [.. prices.SelectMany(p => p.Quotes).Where(q => q.Shop == shop)];
                return new ShopTotal(shop, found.Sum(q => q.Cost), found.Count,
                    [.. prices.Where(p => p.Quotes.All(q => q.Shop != shop)).Select(p => p.Name)]);
            }),
        ];
        return new(prices, totals);
    }

    /// <summary>One pack if the amounts cannot be compared with its content.</summary>
    private static int PacksOf(ShopProduct product, ShoppingItem item, Ingredient? ingredient)
    {
        // loose fruit and vegetables are priced per piece
        if (product.Pack is null && item.Amounts is [{ Unit: var unit, Value: var pieces }] && unit == Unit.Piece)
            return (int)Math.Max(Math.Ceiling(pieces - Tolerance), 1);
        if (product.Pack is not { } pack || item.Amounts.Count == 0) return 1;
        decimal needed = 0;
        foreach (var amount in item.Amounts)
        {
            var converted = amount.Converted;
            var value = converted.Unit == pack.Unit ? converted.Value : ingredient?.In(pack.Unit, amount);
            // packs of the list are packs of the shop
            if (value is null && amount.Unit == Unit.Pack) value = amount.Value * pack.Value;
            if (value is null) return 1;
            needed += value.Value;
        }

        return (int)Math.Max(Math.Ceiling(needed / pack.Value - Tolerance), 1);
    }
}
