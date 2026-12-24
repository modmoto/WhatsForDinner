using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class PushSubscriptionDoc
{
    [BsonId] public string Endpoint { get; set; } = "";
    public string UserId { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
}

internal sealed class SeenWeekDoc
{
    /// <summary>Household and ISO week.</summary>
    public string Id { get; set; } = "";
}

internal sealed class ReminderRepository(MongoContext context) : IReminderRepository
{
    public Task SaveAsync(PushSubscription subscription, CancellationToken ct = default) =>
        context.PushSubscriptions.ReplaceOneAsync(d => d.Endpoint == subscription.Endpoint,
            new PushSubscriptionDoc
            {
                Endpoint = subscription.Endpoint,
                UserId = subscription.UserId,
                P256dh = subscription.P256dh,
                Auth = subscription.Auth,
            },
            new ReplaceOptions { IsUpsert = true }, ct);

    public Task RemoveAsync(string userId, string endpoint, CancellationToken ct = default) =>
        context.PushSubscriptions.DeleteOneAsync(d => d.Endpoint == endpoint && d.UserId == userId, ct);

    public async Task<IReadOnlyList<PushSubscription>> SubscriptionsAsync(CancellationToken ct = default) =>
    [
        .. (await context.PushSubscriptions.Find(Builders<PushSubscriptionDoc>.Filter.Empty).ToListAsync(ct))
            .Select(d => new PushSubscription(d.UserId, d.Endpoint, d.P256dh, d.Auth)),
    ];

    public Task MarkSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var id = IdOf(householdId, week);
        return context.SeenWeeks.ReplaceOneAsync(d => d.Id == id, new SeenWeekDoc { Id = id },
            new ReplaceOptions { IsUpsert = true }, ct);
    }

    public Task<bool> WasSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var id = IdOf(householdId, week);
        return context.SeenWeeks.Find(d => d.Id == id).AnyAsync(ct);
    }

    private static string IdOf(Guid householdId, IsoWeek week) => $"{householdId:N}/{week}";
}
