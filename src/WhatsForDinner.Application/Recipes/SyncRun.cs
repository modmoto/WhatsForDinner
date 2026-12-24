namespace WhatsForDinner.Application.Recipes;

public enum SyncState
{
    Running,
    Done,

    /// <summary>The source refused a request.</summary>
    Refused,

    /// <summary>Stopped because of errors, or there was no menu at all.</summary>
    Failed,
}

/// <summary>What a sync of the weekly menus has done.</summary>
public sealed record SyncRun(DateTimeOffset StartedAt)
{
    public DateTimeOffset? FinishedAt { get; init; }
    public SyncState State { get; init; } = SyncState.Running;
    public int Weeks { get; init; }
    public int Dishes { get; init; }
    public int PagesRead { get; init; }
    public int NewRecipes { get; init; }
    public int ChangedRecipes { get; init; }
    public int Failures { get; init; }

    /// <summary>Names of the first dishes or weeks that failed.</summary>
    public IReadOnlyList<string> Failed { get; init; } = [];

    /// <summary>What went wrong, null if everything worked.</summary>
    public string? Problem { get; init; }
}
