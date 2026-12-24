using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class PantryItemDoc
{
    /// <summary>Household and ingredient, so there is one item for both.</summary>
    public string Id { get; set; } = "";

    public Guid HouseholdId { get; set; }
    public string IngredientId { get; set; } = "";
    public string Unit { get; set; } = "";

    /// <summary>Null: never counted.</summary>
    public PantryCountDoc? Counted { get; set; }

    public List<PantryAdditionDoc> Additions { get; set; } = [];
}

internal sealed class PantryCountDoc
{
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Value { get; set; }

    public DateTime At { get; set; }
    public bool IsGuess { get; set; }
}

/// <summary>The week of the shopping list, and the one it was added in.</summary>
internal sealed class PantryAdditionDoc
{
    public int ListYear { get; set; }
    public int ListWeek { get; set; }
    public int Year { get; set; }
    public int Week { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Value { get; set; }
}

internal sealed class PantryRepository(MongoContext context) : IPantryRepository
{
    public async Task<IReadOnlyList<PantryItem>> ListAsync(Guid householdId, CancellationToken ct = default) =>
        [.. (await context.PantryItems.Find(d => d.HouseholdId == householdId).ToListAsync(ct)).Select(ToDomain)];

    public Task SaveAsync(PantryItem item, CancellationToken ct = default)
    {
        var doc = new PantryItemDoc
        {
            Id = IdOf(item.HouseholdId, item.IngredientId),
            HouseholdId = item.HouseholdId,
            IngredientId = item.IngredientId,
            Unit = item.Unit.Code,
            Counted = item.Counted is { } c
                ? new PantryCountDoc { Value = c.Value, At = c.At.UtcDateTime, IsGuess = c.IsGuess }
                : null,
            Additions =
            [
                .. item.Additions.Select(a => new PantryAdditionDoc
                {
                    ListYear = a.List.Year, ListWeek = a.List.Week, Year = a.Week.Year, Week = a.Week.Week, Value = a.Value,
                }),
            ],
        };
        return context.PantryItems.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }

    public Task RemoveAsync(Guid householdId, string ingredientId, CancellationToken ct = default)
    {
        var id = IdOf(householdId, ingredientId);
        return context.PantryItems.DeleteOneAsync(d => d.Id == id, ct);
    }

    private static string IdOf(Guid householdId, string ingredientId) => $"{householdId:N}/{ingredientId}";

    private static PantryItem ToDomain(PantryItemDoc d) => PantryItem.Restore(d.HouseholdId, d.IngredientId, Unit.Of(d.Unit),
        d.Counted is { } c ? new PantryCount(c.Value, new DateTimeOffset(c.At, TimeSpan.Zero), c.IsGuess) : null,
        [
            .. d.Additions.Select(a =>
                new PantryAddition(new IsoWeek(a.ListYear, a.ListWeek), new IsoWeek(a.Year, a.Week), a.Value)),
        ]);
}
