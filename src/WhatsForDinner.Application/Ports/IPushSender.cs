using WhatsForDinner.Domain.Notifications;

namespace WhatsForDinner.Application.Ports;

public enum PushResult
{
    Sent,

    /// <summary>The device no longer takes messages.</summary>
    Gone,

    Failed,
}

public interface IPushSender
{
    Task<PushResult> SendAsync(PushSubscription subscription, Reminder reminder, CancellationToken ct = default);
}
