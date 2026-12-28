using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Tests;

public sealed class CheckAccessTests
{
    private readonly InMemoryTrialRepository _trials = new();
    private readonly Clock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<Access> CheckAsync(bool hasRole = false) =>
        new CheckAccess(_trials, _clock).ExecuteAsync("anna", hasRole, Ct);

    [Fact]
    public async Task A_new_user_has_seven_days_from_the_first_visit()
    {
        var first = await CheckAsync();
        _clock.Now = first.Until!.Value.AddSeconds(-1);
        var last = await CheckAsync();
        _clock.Now = first.Until.Value;

        Assert.True(last.MayUse);
        Assert.False((await CheckAsync()).MayUse);
    }

    [Fact]
    public async Task The_role_gives_access_after_the_trial()
    {
        await CheckAsync();
        _clock.Now += Trial.Duration;

        Assert.True((await CheckAsync(hasRole: true)).MayUse);
        Assert.True((await _trials.FindAsync("anna", Ct))!.Approved);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
    }
}
