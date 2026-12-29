using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>Hands work to the separate sync process (Hangfire). The API only enqueues, it never syncs itself.</summary>
public interface ISyncQueue
{
    void RequestWeekMenuSync();

    /// <summary>The next part of the archive sync of this run.</summary>
    void RequestArchiveSync(Guid run);

    void RequestPriceSync(Guid householdId, IsoWeek week, IReadOnlyList<string> keys);
}
