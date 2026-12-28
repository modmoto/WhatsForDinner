using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Households;

/// <summary>Until: the end of the trial, null for a user with the role.</summary>
public sealed record Access(bool MayUse, DateTimeOffset? Until = null);

/// <summary>Users with the role may use the app, everyone else for the days of the trial.</summary>
public sealed class CheckAccess(ITrialRepository trials, IClock clock)
{
    public async Task<Access> ExecuteAsync(string userId, bool hasRole, CancellationToken ct = default)
    {
        if (hasRole)
        {
            await trials.ApproveAsync(userId, ct);
            return new Access(true);
        }

        var trial = await trials.StartOrFindAsync(userId, clock.Now, ct);
        return new Access(trial.IsRunning(clock.Now), trial.EndsAt);
    }
}
