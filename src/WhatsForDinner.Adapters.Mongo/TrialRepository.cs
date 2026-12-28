using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class TrialDoc
{
    [BsonId] public string UserId { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public bool Approved { get; set; }
}

internal sealed class TrialRepository(MongoContext context) : ITrialRepository
{
    public async Task<Trial> StartOrFindAsync(string userId, DateTimeOffset now, CancellationToken ct = default)
    {
        if (await FindAsync(userId, ct) is { } existing) return existing;

        try
        {
            await context.Trials.InsertOneAsync(new TrialDoc { UserId = userId, StartedAt = now.UtcDateTime },
                cancellationToken: ct);
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // a parallel request of the same user was faster
        }

        return (await FindAsync(userId, ct))!;
    }

    public async Task<Trial?> FindAsync(string userId, CancellationToken ct = default) =>
        await context.Trials.Find(d => d.UserId == userId).FirstOrDefaultAsync(ct) is { } d
            ? new Trial(d.UserId, new DateTimeOffset(d.StartedAt, TimeSpan.Zero), d.Approved)
            : null;

    public Task ApproveAsync(string userId, CancellationToken ct = default) =>
        context.Trials.UpdateOneAsync(d => d.UserId == userId && !d.Approved,
            Builders<TrialDoc>.Update.Set(d => d.Approved, true), cancellationToken: ct);
}
