using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class ShoppingTickDoc
{
    /// <summary>Household, ISO week and key of the item, so there is one tick for them.</summary>
    public string Id { get; set; } = "";

    public Guid HouseholdId { get; set; }
    public int Year { get; set; }
    public int Week { get; set; }
    public string Key { get; set; } = "";
    public TickState State { get; set; }
    public List<TickedAmountDoc> Amounts { get; set; } = [];
    public bool IsStockUp { get; set; }
}

internal sealed class TickedAmountDoc
{
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Value { get; set; }

    public string Unit { get; set; } = "";
}

internal sealed class ShoppingTickRepository(MongoContext context) : IShoppingTickRepository
{
    public async Task<IReadOnlyDictionary<string, Tick>> ListAsync(
        Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var (year, number) = (week.Year, week.Week);
        var docs = await context.ShoppingTicks
            .Find(d => d.HouseholdId == householdId && d.Year == year && d.Week == number).ToListAsync(ct);
        return docs.ToDictionary(d => d.Key,
            d => new Tick(d.State, [.. d.Amounts.Select(a => new Amount(a.Value, Unit.Of(a.Unit)))], d.IsStockUp));
    }

    public Task SaveAsync(Guid householdId, IsoWeek week, string key, Tick tick, CancellationToken ct = default)
    {
        var doc = new ShoppingTickDoc
        {
            Id = IdOf(householdId, week, key),
            HouseholdId = householdId,
            Year = week.Year,
            Week = week.Week,
            Key = key,
            State = tick.State,
            Amounts = [.. tick.Amounts.Select(a => new TickedAmountDoc { Value = a.Value, Unit = a.Unit.Code })],
            IsStockUp = tick.IsStockUp,
        };
        return context.ShoppingTicks.ReplaceOneAsync(
            d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }

    public Task RemoveAsync(Guid householdId, IsoWeek week, string key, CancellationToken ct = default)
    {
        var id = IdOf(householdId, week, key);
        return context.ShoppingTicks.DeleteOneAsync(d => d.Id == id, ct);
    }

    private static string IdOf(Guid householdId, IsoWeek week, string key) => $"{householdId:N}/{week}/{key}";
}
