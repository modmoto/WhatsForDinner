using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public sealed class WeekReminderTests
{
    // 2026-12-24 is a Thursday in week 52
    [Theory]
    [InlineData("2026-12-24T16:00:00Z", ReminderKind.NewWeek, 2026, 53)]
    [InlineData("2026-12-27T16:00:00Z", ReminderKind.Pending, 2026, 53)]
    [InlineData("2026-12-28T16:00:00Z", ReminderKind.Pending, 2026, 53)]
    [InlineData("2026-12-30T16:00:00Z", ReminderKind.Pending, 2026, 53)]
    [InlineData("2026-12-31T16:00:00Z", ReminderKind.NewWeek, 2027, 1)]
    public void The_next_week_from_thursday_the_running_one_until_wednesday(
        string now, ReminderKind kind, int year, int week) =>
        Assert.Equal(new Reminder(kind, new IsoWeek(year, week)), WeekReminder.Due(DateTimeOffset.Parse(now)));

    [Theory]
    [InlineData("https://web.push.apple.com/abc")]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc")]
    public void Takes_the_push_services(string endpoint) =>
        Assert.Equal(endpoint, PushSubscription.Create("user", endpoint, "key", "auth").Endpoint);

    [Theory]
    [InlineData("http://web.push.apple.com/abc")]
    [InlineData("https://localhost/abc")]
    [InlineData("https://web.push.apple.com.example.org/abc")]
    [InlineData("https://web.push.apple.com:8443/abc")]
    public void Refuses_other_addresses(string endpoint) =>
        Assert.Equal(DomainError.PushSubscriptionInvalid,
            Assert.Throws<DomainException>(() => PushSubscription.Create("user", endpoint, "key", "auth")).Error);
}
