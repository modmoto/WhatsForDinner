using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class OfferDoc
{
    /// <summary>Shop and key of the item.</summary>
    public string Id { get; set; } = "";

    [BsonRepresentation(BsonType.String)]
    public Shop Shop { get; set; }

    public string Key { get; set; } = "";
    public List<ProductDoc> Products { get; set; } = [];
    public DateTime At { get; set; }
}

internal sealed class ProductDoc
{
    public string Name { get; set; } = "";

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Price { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Aisle? Aisle { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? PackValue { get; set; }

    public string? PackUnit { get; set; }
}

internal sealed class PriceRepository(MongoContext context) : IPriceRepository
{
    public async Task<IReadOnlyList<StoredOffer>> OffersAsync(
        IReadOnlyList<string> keys, CancellationToken ct = default)
    {
        var docs = await context.Offers.Find(Builders<OfferDoc>.Filter.In(d => d.Key, keys)).ToListAsync(ct);
        return
        [
            .. docs.Select(d => new StoredOffer(
                new Offer(d.Shop, d.Key, [.. d.Products.Select(p => new ShopProduct(p.Name, p.Price,
                    p is { PackValue: { } value, PackUnit: { } unit } ? new Amount(value, Unit.Of(unit)) : null, p.Aisle))]),
                new DateTimeOffset(d.At, TimeSpan.Zero))),
        ];
    }

    public Task SaveOfferAsync(StoredOffer offer, CancellationToken ct = default)
    {
        var doc = new OfferDoc
        {
            Id = $"{offer.Offer.Shop}/{offer.Offer.Key}",
            Shop = offer.Offer.Shop,
            Key = offer.Offer.Key,
            Products = [.. offer.Offer.Products.Select(p => new ProductDoc
            {
                Name = p.Name, Price = p.Price, Aisle = p.Aisle, PackValue = p.Pack?.Value, PackUnit = p.Pack?.Unit.Code,
            })],
            At = offer.At.UtcDateTime,
        };
        return context.Offers.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }
}
