using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

public enum ArchiveState
{
    NeverStarted,
    Running,
    Stopped,
    Done,

    /// <summary>The source refused a request.</summary>
    Refused,

    /// <summary>Stopped because of errors.</summary>
    Failed,

    /// <summary>Stopped because the disk of the files gets full.</summary>
    DiskFull,
}

/// <summary>
/// The sync of all recipes. Run changes with every start and stop, so work queued before knows it is obsolete.
/// ListedAt null: the list of recipes is still to be read.
/// </summary>
public sealed record ArchiveSync(ArchiveState State, Guid Run)
{
    public static readonly ArchiveSync None = new(ArchiveState.NeverStarted, Guid.Empty);

    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public DateTimeOffset? ListedAt { get; init; }
    public int FailuresInARow { get; init; }
}

public enum ArchivePageState
{
    Pending,
    Done,

    /// <summary>There is no recipe at the address.</summary>
    Gone,
    Failed,
}

/// <summary>One recipe of the source's list and whether it was read.</summary>
public sealed record ArchivePage(Uri Page, string? RecipeId, DateTimeOffset? ChangedAt)
{
    public ArchivePageState State { get; init; } = ArchivePageState.Pending;
    public int ParserVersion { get; init; }

    /// <summary>The entry after the list was read again. Null: it stays as it is.</summary>
    public ArchivePage? ListedAgain(ArchiveRecipe listed, int parserVersion)
    {
        if (State == ArchivePageState.Pending && ChangedAt == listed.ChangedAt) return null;
        var due = State == ArchivePageState.Failed || ChangedAt != listed.ChangedAt || ParserVersion < parserVersion;
        return due ? new ArchivePage(Page, listed.RecipeId, listed.ChangedAt) : null;
    }
}

public sealed record ArchiveCounts(int Total, int Done, int Failed, int Gone);

public sealed class ArchiveOptions
{
    /// <summary>Recipes the source made longer ago are left out.</summary>
    public int Months { get; set; } = 24;

    /// <summary>The sync stops when less is free on the disk of the files.</summary>
    public double KeepFreeGigabytes { get; set; } = 5;

    public long KeepFreeBytes => (long)(KeepFreeGigabytes * 1e9);
}
