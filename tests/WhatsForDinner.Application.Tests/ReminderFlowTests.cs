using WhatsForDinner.Application.Notifications;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public sealed class ReminderFlowTests
{
    private static readonly IsoWeek Next = new(2026, 53);
    private readonly Reminders _reminders = new();
    private readonly Sender _sender = new();
    private readonly InMemoryHouseholdRepository _households = new();
    private readonly Clock _clock = new();
    private readonly InMemoryTrialRepository _trials = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<ReminderResult> SendAsync() =>
        new SendWeekReminders(_reminders, _households, _sender, _trials, _clock).ExecuteAsync(Ct);

    private async Task<Household> SubscribedAsync(string user)
    {
        var household = Household.Create(user, null);
        await _households.TryAddAsync(household, Ct);
        await new SubscribeToReminders(_reminders).ExecuteAsync(
            user, $"https://web.push.apple.com/{user}", "key", "auth", Ct);
        return household;
    }

    [Fact]
    public async Task Reminds_each_day_until_someone_has_looked_at_the_week()
    {
        var household = await SubscribedAsync("anna");

        await SendAsync();
        _clock.Now = _clock.Now.AddDays(1);
        await SendAsync();
        await new MarkWeekSeen(_reminders, _clock).ExecuteAsync(household.Id, Next, Ct);
        _clock.Now = _clock.Now.AddDays(1);
        await SendAsync();

        Assert.Equal(
            [new Reminder(ReminderKind.NewWeek, Next), new Reminder(ReminderKind.Pending, Next)], _sender.Sent);
    }

    [Fact]
    public async Task The_running_week_does_not_count_for_the_next()
    {
        var household = await SubscribedAsync("anna");
        await new MarkWeekSeen(_reminders, _clock).ExecuteAsync(household.Id, new IsoWeek(2026, 52), Ct);

        Assert.Equal(1, (await SendAsync()).Sent);
    }

    [Fact]
    public async Task Forgets_a_device_that_is_gone()
    {
        await SubscribedAsync("anna");
        _sender.Result = PushResult.Gone;

        Assert.Equal(new ReminderResult(0, 1, 0), await SendAsync());
        Assert.Empty(await _reminders.SubscriptionsAsync(Ct));
    }

    [Fact]
    public async Task Nobody_is_reminded_after_the_trial_without_approval()
    {
        await SubscribedAsync("anna");
        await SubscribedAsync("ben");
        await _trials.StartOrFindAsync("anna", _clock.Now - Trial.Duration, Ct);
        await _trials.StartOrFindAsync("ben", _clock.Now - Trial.Duration, Ct);
        await _trials.ApproveAsync("ben", Ct);

        Assert.Equal(1, (await SendAsync()).Sent);
    }

    private sealed class Clock : IClock
    {
        // a Thursday
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 16, 0, 0, TimeSpan.Zero);
    }

    private sealed class Sender : IPushSender
    {
        public List<Reminder> Sent { get; } = [];
        public PushResult Result { get; set; } = PushResult.Sent;

        public Task<PushResult> SendAsync(PushSubscription subscription, Reminder reminder, CancellationToken ct = default)
        {
            Sent.Add(reminder);
            return Task.FromResult(Result);
        }
    }

    private sealed class Reminders : IReminderRepository
    {
        private readonly Dictionary<string, PushSubscription> _subscriptions = [];
        private readonly HashSet<(Guid, IsoWeek)> _seen = [];

        public Task SaveAsync(PushSubscription subscription, CancellationToken ct = default)
        {
            _subscriptions[subscription.Endpoint] = subscription;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string userId, string endpoint, CancellationToken ct = default)
        {
            _subscriptions.Remove(endpoint);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PushSubscription>> SubscriptionsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PushSubscription>>([.. _subscriptions.Values]);

        public Task MarkSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
        {
            _seen.Add((householdId, week));
            return Task.CompletedTask;
        }

        public Task<bool> WasSeenAsync(Guid householdId, IsoWeek week, CancellationToken ct = default) =>
            Task.FromResult(_seen.Contains((householdId, week)));
    }
}
