using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class SentNoteLineDoc
{
    /// <summary>Household, ISO week and key of the item.</summary>
    public string Id { get; set; } = "";

    public Guid HouseholdId { get; set; }
    public int Year { get; set; }
    public int Week { get; set; }
    public string Key { get; set; } = "";
    public List<TickedAmountDoc> Amounts { get; set; } = [];
}

internal sealed class SentNoteLineRepository(MongoContext context) : ISentNoteLineRepository
{
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<Amount>>> ListAsync(
        Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var (year, number) = (week.Year, week.Week);
        var docs = await context.SentNoteLines
            .Find(d => d.HouseholdId == householdId && d.Year == year && d.Week == number).ToListAsync(ct);
        return docs.ToDictionary(d => d.Key,
            d => (IReadOnlyList<Amount>)[.. d.Amounts.Select(a => new Amount(a.Value, Unit.Of(a.Unit)))]);
    }

    public Task SaveAsync(Guid householdId, IsoWeek week, IReadOnlyDictionary<string, IReadOnlyList<Amount>> lines,
        CancellationToken ct = default)
    {
        var writes = lines.Select(line =>
        {
            var doc = new SentNoteLineDoc
            {
                Id = $"{householdId:N}/{week}/{line.Key}",
                HouseholdId = householdId,
                Year = week.Year,
                Week = week.Week,
                Key = line.Key,
                Amounts = [.. line.Value.Select(a => new TickedAmountDoc { Value = a.Value, Unit = a.Unit.Code })],
            };
            return new ReplaceOneModel<SentNoteLineDoc>(
                Builders<SentNoteLineDoc>.Filter.Eq(d => d.Id, doc.Id), doc) { IsUpsert = true };
        }).ToList();
        return writes.Count == 0 ? Task.CompletedTask : context.SentNoteLines.BulkWriteAsync(writes, cancellationToken: ct);
    }
}
