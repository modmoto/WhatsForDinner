using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

public sealed class RequestWeekMenuSync(ISyncQueue queue, ISyncRunRepository runs, IClock clock)
{
    private static readonly TimeSpan NotAgainWithin = TimeSpan.FromHours(12);

    public void Execute() => queue.RequestWeekMenuSync();

    /// <summary>
    /// For the start of the sync process: many starts in a row do not ask the source again and again, but a new
    /// database or an interrupted run does not wait for the next day.
    /// </summary>
    public async Task ExecuteIfDueAsync(CancellationToken ct = default)
    {
        var last = await runs.LatestAsync(ct);
        if (last is null || last.State == SyncState.Running || clock.Now - last.StartedAt >= NotAgainWithin) Execute();
    }
}

public sealed class GetLatestSyncRun(ISyncRunRepository runs)
{
    public Task<SyncRun?> ExecuteAsync(CancellationToken ct = default) => runs.LatestAsync(ct);
}
