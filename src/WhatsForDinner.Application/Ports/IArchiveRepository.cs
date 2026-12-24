using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>The state of the archive sync and the list of recipes it works through.</summary>
public interface IArchiveRepository
{
    Task<ArchiveSync> LoadAsync(CancellationToken ct = default);

    Task SaveAsync(ArchiveSync sync, CancellationToken ct = default);

    /// <summary>For the running sync. False, and nothing stored: it was stopped or started anew meanwhile.</summary>
    Task<bool> UpdateAsync(ArchiveSync sync, CancellationToken ct = default);

    Task<IReadOnlyList<ArchivePage>> AllPagesAsync(CancellationToken ct = default);

    /// <summary>Adds or replaces the pages of these addresses.</summary>
    Task SavePagesAsync(IReadOnlyList<ArchivePage> pages, CancellationToken ct = default);

    Task RemovePagesAsync(IReadOnlyList<Uri> pages, CancellationToken ct = default);

    /// <summary>The latest changed first: the oldest recipes of the source are mostly empty.</summary>
    Task<IReadOnlyList<ArchivePage>> PendingAsync(int count, CancellationToken ct = default);

    Task<ArchiveCounts> CountAsync(CancellationToken ct = default);
}
