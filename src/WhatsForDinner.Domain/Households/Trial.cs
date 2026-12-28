namespace WhatsForDinner.Domain.Households;

/// <summary>
/// The first days of a new user, who may use the app without the premium role. Approved: had the role once.
/// </summary>
public sealed record Trial(string UserId, DateTimeOffset StartedAt, bool Approved = false)
{
    public static readonly TimeSpan Duration = TimeSpan.FromDays(7);

    public DateTimeOffset EndsAt => StartedAt + Duration;

    public bool IsRunning(DateTimeOffset now) => now < EndsAt;

    public bool IsLockedOut(DateTimeOffset now) => !Approved && !IsRunning(now);
}
