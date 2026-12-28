using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Notifications;

public sealed class SubscribeToReminders(IReminderRepository reminders)
{
    public Task ExecuteAsync(string userId, string endpoint, string p256dh, string auth,
        CancellationToken ct = default) =>
        reminders.SaveAsync(PushSubscription.Create(userId, endpoint, p256dh, auth), ct);
}

public sealed class UnsubscribeFromReminders(IReminderRepository reminders)
{
    public Task ExecuteAsync(string userId, string endpoint, CancellationToken ct = default) =>
        reminders.RemoveAsync(userId, endpoint, ct);
}

/// <summary>Someone of the household looked at what there is for a week: no more reminders for it.</summary>
public sealed class MarkWeekSeen(IReminderRepository reminders, IClock clock)
{
    public async Task ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (WeekPlan.OpenWeeks(clock.Now).Contains(week)) await reminders.MarkSeenAsync(householdId, week, ct);
    }
}

public sealed record ReminderResult(int Sent, int Removed, int Failed);

/// <summary>Meant to run once a day.</summary>
public sealed class SendWeekReminders(
    IReminderRepository reminders, IHouseholdRepository households, IPushSender sender,
    ITrialRepository trials, IClock clock)
{
    public async Task<ReminderResult> ExecuteAsync(CancellationToken ct = default)
    {
        var reminder = WeekReminder.Due(clock.Now);
        var (sent, removed, failed) = (0, 0, 0);
        foreach (var subscription in await reminders.SubscriptionsAsync(ct))
        {
            if (await trials.FindAsync(subscription.UserId, ct) is { } trial && trial.IsLockedOut(clock.Now)) continue;
            var household = await households.FindByMemberAsync(subscription.UserId, ct);
            if (household is null || await reminders.WasSeenAsync(household.Id, reminder.Week, ct)) continue;

            switch (await sender.SendAsync(subscription, reminder, ct))
            {
                case PushResult.Sent:
                    sent++;
                    break;
                case PushResult.Gone:
                    await reminders.RemoveAsync(subscription.UserId, subscription.Endpoint, ct);
                    removed++;
                    break;
                default:
                    failed++;
                    break;
            }
        }

        return new ReminderResult(sent, removed, failed);
    }
}
