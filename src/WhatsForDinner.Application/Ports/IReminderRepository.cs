using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface IReminderRepository
{
    /// <summary>One per endpoint: a device that subscribes again replaces its entry.</summary>
    Task SaveAsync(PushSubscription subscription, CancellationToken ct = default);

    Task RemoveAsync(string userId, string endpoint, CancellationToken ct = default);

    Task<IReadOnlyList<PushSubscription>> SubscriptionsAsync(CancellationToken ct = default);

    Task MarkSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default);

    Task<bool> WasSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default);
}
