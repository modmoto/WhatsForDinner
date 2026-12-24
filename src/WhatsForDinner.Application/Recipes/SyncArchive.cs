using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

/// <summary>
/// Reads all recipes of the source, a few minutes at a time, then queues the rest. What was read is noted, so it goes
/// on where it ended. Runs in the sync process.
/// </summary>
public sealed class SyncArchive(
    IRecipeSource source,
    IRecipeRepository recipes,
    IRecipeFiles files,
    RecipeImport import,
    IArchiveRepository archive,
    ISyncQueue queue,
    ArchiveOptions options,
    IClock clock,
    ILogger<SyncArchive> log)
{
    public static readonly TimeSpan Slice = TimeSpan.FromMinutes(5);
    public const int FailuresInARow = 10;
    private const int Batch = 20;

    public async Task ExecuteAsync(Guid run, CancellationToken ct = default)
    {
        var sync = await archive.LoadAsync(ct);
        if (!IsCurrent(sync, run)) return;
        try
        {
            if (await ReadAsync(sync, ct)) queue.RequestArchiveSync(run);
        }
        catch (SourceRefusedException e)
        {
            log.LogWarning("Archive sync stopped: {Reason}", e.Message);
            await EndAsync(run, ArchiveState.Refused, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogError(e, "Archive sync stopped");
            await EndAsync(run, ArchiveState.Failed, ct);
        }
    }

    /// <summary>True: there is more to do and this run is still wanted.</summary>
    private async Task<bool> ReadAsync(ArchiveSync sync, CancellationToken ct)
    {
        var until = clock.Now + Slice;
        if (sync.ListedAt is null)
        {
            if (IsDiskFull()) return await EndAsync(sync.Run, ArchiveState.DiskFull, ct);
            await ListAsync(ct);
            sync = sync with { ListedAt = clock.Now, UpdatedAt = clock.Now };
            if (!await archive.UpdateAsync(sync, ct)) return false;
        }

        while (true)
        {
            var pending = await archive.PendingAsync(Batch, ct);
            if (pending.Count == 0) return await EndAsync(sync.Run, ArchiveState.Done, ct);

            foreach (var page in pending)
            {
                if (!IsCurrent(await archive.LoadAsync(ct), sync.Run)) return false;
                if (IsDiskFull()) return await EndAsync(sync.Run, ArchiveState.DiskFull, ct);

                var state = await TryReadAsync(page, ct);
                await archive.SavePagesAsync([page with { State = state, ParserVersion = source.ParserVersion }], ct);
                sync = sync with
                {
                    FailuresInARow = state == ArchivePageState.Failed ? sync.FailuresInARow + 1 : 0,
                    UpdatedAt = clock.Now,
                };
                if (!await archive.UpdateAsync(sync, ct)) return false;
                if (sync.FailuresInARow >= FailuresInARow) return await EndAsync(sync.Run, ArchiveState.Failed, ct);
                if (clock.Now >= until) return true;
            }
        }
    }

    private async Task ListAsync(CancellationToken ct)
    {
        var listed = await source.FetchArchiveAsync(ct);
        var known = (await archive.AllPagesAsync(ct)).ToDictionary(p => p.Page);
        List<ArchivePage> changed =
        [
            .. listed.Select(r => known.TryGetValue(r.Page, out var page)
                    ? page.ListedAgain(r, source.ParserVersion)
                    : new ArchivePage(r.Page, r.RecipeId, r.ChangedAt))
                .OfType<ArchivePage>(),
        ];
        await archive.SavePagesAsync(changed, ct);
    }

    private async Task<ArchivePageState> TryReadAsync(ArchivePage page, CancellationToken ct)
    {
        try
        {
            if (await IsStoredAsync(page, ct)) return ArchivePageState.Done;
            if (await source.FetchRecipeAsync(page.Page, ct) is not { } recipe) return ArchivePageState.Gone;
            await import.StoreAsync(recipe, () => { }, ct);
            return ArchivePageState.Done;
        }
        catch (Exception e) when (e is not SourceRefusedException && !ct.IsCancellationRequested)
        {
            log.LogWarning(e, "Archive sync failed for {Page}", page.Page);
            return ArchivePageState.Failed;
        }
    }

    /// <summary>Such as a dish of a menu: nothing has to be asked for it.</summary>
    private async Task<bool> IsStoredAsync(ArchivePage page, CancellationToken ct)
    {
        if (page.RecipeId is not { } id || await recipes.FindBySourceAsync(id, ct) is not { } stored) return false;
        if (stored.ParserVersion < source.ParserVersion || stored.UpdatedAt is not { } updated) return false;
        if (page.ChangedAt is { } changed && updated < changed) return false;
        foreach (var file in stored.Files)
            if (!await files.ExistsAsync(stored.Recipe.Id, file.Name, ct))
                return false;
        return true;
    }

    private bool IsDiskFull() => files.FreeBytes() < options.KeepFreeBytes;

    private static bool IsCurrent(ArchiveSync sync, Guid run) => sync.State == ArchiveState.Running && sync.Run == run;

    /// <summary>Always false: nothing more to do.</summary>
    private async Task<bool> EndAsync(Guid run, ArchiveState state, CancellationToken ct)
    {
        var sync = await archive.LoadAsync(ct);
        if (IsCurrent(sync, run))
            await archive.UpdateAsync(sync with { State = state, UpdatedAt = clock.Now }, ct);
        return false;
    }
}
