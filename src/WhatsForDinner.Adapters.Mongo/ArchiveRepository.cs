using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class ArchiveSyncDoc
{
    public string Id { get; set; } = "";
    public ArchiveState State { get; set; }
    public Guid Run { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset? ListedAt { get; set; }
    public int FailuresInARow { get; set; }
}

internal sealed class ArchivePageDoc
{
    /// <summary>The address.</summary>
    public string Id { get; set; } = "";

    public string? RecipeId { get; set; }

    [BsonRepresentation(BsonType.DateTime)]
    public DateTimeOffset? ChangedAt { get; set; }
    public ArchivePageState State { get; set; }
    public int ParserVersion { get; set; }
}

internal sealed class ArchiveRepository(MongoContext context) : IArchiveRepository
{
    private const string Key = "archive";
    private const int Bulk = 1000;

    public async Task<ArchiveSync> LoadAsync(CancellationToken ct = default) =>
        await context.ArchiveSyncs.Find(d => d.Id == Key).FirstOrDefaultAsync(ct) is { } d
            ? new ArchiveSync(d.State, d.Run)
            {
                StartedAt = d.StartedAt, UpdatedAt = d.UpdatedAt, ListedAt = d.ListedAt,
                FailuresInARow = d.FailuresInARow,
            }
            : ArchiveSync.None;

    public Task SaveAsync(ArchiveSync sync, CancellationToken ct = default) =>
        context.ArchiveSyncs.ReplaceOneAsync(
            d => d.Id == Key, ToDoc(sync), new ReplaceOptions { IsUpsert = true }, ct);

    public async Task<bool> UpdateAsync(ArchiveSync sync, CancellationToken ct = default)
    {
        var result = await context.ArchiveSyncs.ReplaceOneAsync(
            d => d.Id == Key && d.Run == sync.Run && d.State == ArchiveState.Running, ToDoc(sync), cancellationToken: ct);
        return result.MatchedCount > 0;
    }

    public async Task<IReadOnlyList<ArchivePage>> AllPagesAsync(CancellationToken ct = default) =>
        [.. (await context.ArchivePages.Find(_ => true).ToListAsync(ct)).Select(ToDomain)];

    public async Task SavePagesAsync(IReadOnlyList<ArchivePage> pages, CancellationToken ct = default)
    {
        foreach (var part in pages.Chunk(Bulk))
            await context.ArchivePages.BulkWriteAsync(part.Select(page =>
            {
                var doc = new ArchivePageDoc
                {
                    Id = page.Page.AbsoluteUri, RecipeId = page.RecipeId, ChangedAt = page.ChangedAt,
                    State = page.State, ParserVersion = page.ParserVersion,
                };
                return new ReplaceOneModel<ArchivePageDoc>(
                    Builders<ArchivePageDoc>.Filter.Eq(d => d.Id, doc.Id), doc) { IsUpsert = true };
            }), cancellationToken: ct);
    }

    public async Task RemovePagesAsync(IReadOnlyList<Uri> pages, CancellationToken ct = default)
    {
        foreach (var part in pages.Select(p => p.AbsoluteUri).Chunk(Bulk))
            await context.ArchivePages.DeleteManyAsync(Builders<ArchivePageDoc>.Filter.In(d => d.Id, part), ct);
    }

    public async Task<IReadOnlyList<ArchivePage>> PendingAsync(int count, CancellationToken ct = default) =>
    [
        .. (await context.ArchivePages.Find(d => d.State == ArchivePageState.Pending)
                .SortByDescending(d => d.ChangedAt).ThenBy(d => d.Id).Limit(count).ToListAsync(ct))
            .Select(ToDomain),
    ];

    public async Task<ArchiveCounts> CountAsync(CancellationToken ct = default)
    {
        var counts = (await context.ArchivePages.Aggregate()
                .Group(d => d.State, g => new { State = g.Key, Count = g.Count() })
                .ToListAsync(ct))
            .ToDictionary(c => c.State, c => c.Count);
        return new ArchiveCounts(counts.Values.Sum(), counts.GetValueOrDefault(ArchivePageState.Done),
            counts.GetValueOrDefault(ArchivePageState.Failed), counts.GetValueOrDefault(ArchivePageState.Gone));
    }

    private static ArchiveSyncDoc ToDoc(ArchiveSync sync) => new()
    {
        Id = Key, State = sync.State, Run = sync.Run, StartedAt = sync.StartedAt, UpdatedAt = sync.UpdatedAt,
        ListedAt = sync.ListedAt, FailuresInARow = sync.FailuresInARow,
    };

    private static ArchivePage ToDomain(ArchivePageDoc d) =>
        new(new Uri(d.Id), d.RecipeId, d.ChangedAt) { State = d.State, ParserVersion = d.ParserVersion };
}
