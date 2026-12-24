using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Only a person starts the archive sync; it needs a lot of disk space.</summary>
public sealed class StartArchiveSync(
    IArchiveRepository archive, IRecipeFiles files, ISyncQueue queue, ArchiveOptions options, IClock clock)
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var last = await archive.LoadAsync(ct);
        if (last.State == ArchiveState.Running) return;

        var sync = new ArchiveSync(
            files.FreeBytes() < options.KeepFreeBytes ? ArchiveState.DiskFull : ArchiveState.Running, Guid.NewGuid())
        {
            StartedAt = clock.Now,
            UpdatedAt = clock.Now,
        };
        await archive.SaveAsync(sync, ct);
        if (sync.State == ArchiveState.Running) queue.RequestArchiveSync(sync.Run);
    }
}

public sealed class StopArchiveSync(IArchiveRepository archive, IClock clock)
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var sync = await archive.LoadAsync(ct);
        if (sync.State != ArchiveState.Running) return;
        await archive.SaveAsync(sync with { State = ArchiveState.Stopped, Run = Guid.NewGuid(), UpdatedAt = clock.Now }, ct);
    }
}

/// <summary>For the start of the sync process: a sync that was running goes on, no other one starts.</summary>
public sealed class ResumeArchiveSync(IArchiveRepository archive, ISyncQueue queue)
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var sync = await archive.LoadAsync(ct);
        if (sync.State != ArchiveState.Running) return;
        // a new run, so a job still queued from before does not work beside the new one
        // the list is read again: what belongs to it may have changed with the new version
        var resumed = sync with { Run = Guid.NewGuid(), ListedAt = null };
        await archive.SaveAsync(resumed, ct);
        queue.RequestArchiveSync(resumed.Run);
    }
}

public sealed record ArchiveStatus(ArchiveSync Sync, ArchiveCounts Counts, long FreeBytes, long KeepFreeBytes)
{
    public bool CanStart => Sync.State != ArchiveState.Running;
    public bool CanStop => Sync.State == ArchiveState.Running;
}

public sealed class GetArchiveStatus(IArchiveRepository archive, IRecipeFiles files, ArchiveOptions options)
{
    public async Task<ArchiveStatus> ExecuteAsync(CancellationToken ct = default) =>
        new(await archive.LoadAsync(ct), await archive.CountAsync(ct), files.FreeBytes(), options.KeepFreeBytes);
}
