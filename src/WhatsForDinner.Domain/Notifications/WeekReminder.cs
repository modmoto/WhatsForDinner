using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Notifications;

public enum ReminderKind
{
    /// <summary>A week has started, so there is a new next one.</summary>
    NewWeek,

    /// <summary>Nobody of the household has looked at the week yet.</summary>
    Pending,
}

public sealed record Reminder(ReminderKind Kind, IsoWeek Week);

/// <summary>What a household is reminded of each day until it has looked at the week.</summary>
public static class WeekReminder
{
    /// <summary>The next week, from the Monday of the running one on.</summary>
    public static Reminder Due(DateTimeOffset now) => new(
        IsoWeek.LocalTime(now).DayOfWeek == DayOfWeek.Monday ? ReminderKind.NewWeek : ReminderKind.Pending,
        IsoWeek.Of(now).Next());
}
