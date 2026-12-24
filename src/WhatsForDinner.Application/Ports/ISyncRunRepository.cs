using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface ISyncRunRepository
{
    Task<SyncRun?> LatestAsync(CancellationToken ct = default);

    /// <summary>Only the latest run is kept.</summary>
    Task SaveAsync(SyncRun run, CancellationToken ct = default);
}
