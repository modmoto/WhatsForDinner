using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Notifications;

public enum ReminderKind
{
    /// <summary>The next week can be planned since today.</summary>
    NewWeek,

    /// <summary>Nobody of the household has looked at the week yet.</summary>
    Pending,
}

public sealed record Reminder(ReminderKind Kind, IsoWeek Week);

/// <summary>What a household is reminded of each day until it has looked at the week.</summary>
public static class WeekReminder
{
    /// <summary>From Thursday the next week, which is open then; until Wednesday the running one.</summary>
    public static Reminder Due(DateTimeOffset now) => new(
        IsoWeek.LocalTime(now).DayOfWeek == DayOfWeek.Thursday ? ReminderKind.NewWeek : ReminderKind.Pending,
        IsoWeek.Of(now.AddDays(4)));
}
