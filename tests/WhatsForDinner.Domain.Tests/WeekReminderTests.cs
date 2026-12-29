using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public sealed class WeekReminderTests
{
    // 2026-12-28 is a Monday in week 53
    [Theory]
    [InlineData("2026-12-27T16:00:00Z", ReminderKind.Pending, 2026, 53)]
    [InlineData("2026-12-28T16:00:00Z", ReminderKind.NewWeek, 2027, 1)]
    [InlineData("2026-12-31T16:00:00Z", ReminderKind.Pending, 2027, 1)]
    [InlineData("2027-01-03T16:00:00Z", ReminderKind.Pending, 2027, 1)]
    [InlineData("2027-01-04T16:00:00Z", ReminderKind.NewWeek, 2027, 2)]
    public void The_next_week_from_monday_on(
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
