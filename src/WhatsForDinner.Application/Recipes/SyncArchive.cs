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
    RecipePdfs pdfs,
    IArchiveRepository archive,
    ISyncQueue queue,
    ArchiveOptions options,
    IClock clock,
    IJobProgress progress,
    ILogger<SyncArchive> log)
{
    public static readonly TimeSpan Slice = TimeSpan.FromMinutes(5);
    public const int FailuresInARow = 10;
    private const int Batch = 20;
    private int _failed;

    /// <summary>What went wrong in this part, null if everything worked.</summary>
    public async Task<string?> ExecuteAsync(Guid run, CancellationToken ct = default)
    {
        var sync = await archive.LoadAsync(ct);
        if (!IsCurrent(sync, run)) return null;
        _failed = 0;
        try
        {
            log.LogInformation("Archive sync started");
            if (await ReadAsync(sync, ct)) queue.RequestArchiveSync(run);
            var end = await archive.LoadAsync(ct);
            log.LogInformation("Archive sync part ended: {State}", end.State);
            return end.State switch
            {
                ArchiveState.DiskFull => "Stopped: the disk of the files is almost full.",
                ArchiveState.Failed => $"Stopped after {FailuresInARow} failures in a row.",
                _ => _failed > 0 ? $"{_failed} recipes failed, see the log lines." : null,
            };
        }
        catch (SourceRefusedException e)
        {
            log.LogWarning("Archive sync stopped: {Reason}", e.Message);
            await EndAsync(run, ArchiveState.Refused, ct);
            return e.Message;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogError(e, "Archive sync stopped");
            await EndAsync(run, ArchiveState.Failed, ct);
            return e.Message;
        }
    }

    /// <summary>True: there is more to do and this run is still wanted.</summary>
    private async Task<bool> ReadAsync(ArchiveSync sync, CancellationToken ct)
    {
        var until = clock.Now + Slice;
        var read = 0;
        if (sync.ListedAt is null)
        {
            if (IsDiskFull()) return await EndAsync(sync.Run, ArchiveState.DiskFull, ct);
            await ListAsync(ct);
            sync = sync with { ListedAt = clock.Now, UpdatedAt = clock.Now };
            if (!await archive.UpdateAsync(sync, ct)) return false;
        }

        var counts = await archive.CountAsync(ct);
        var handled = counts.Done + counts.Failed + counts.Gone;
        progress.Report("Archive", handled, counts.Total);

        while (true)
        {
            var pending = await archive.PendingAsync(Batch, ct);
            if (pending.Count == 0)
            {
                if (await BuildMissingPdfsAsync(sync.Run, until, ct)) return true;
                return await EndAsync(sync.Run, ArchiveState.Done, ct);
            }

            foreach (var page in pending)
            {
                if (!IsCurrent(await archive.LoadAsync(ct), sync.Run)) return false;
                if (IsDiskFull()) return await EndAsync(sync.Run, ArchiveState.DiskFull, ct);

                var state = await TryReadAsync(page, ct);
                if (state == ArchivePageState.Failed) _failed++;
                await archive.SavePagesAsync([page with { State = state, ParserVersion = source.ParserVersion }], ct);
                sync = sync with
                {
                    FailuresInARow = state == ArchivePageState.Failed ? sync.FailuresInARow + 1 : 0,
                    UpdatedAt = clock.Now,
                };
                if (!await archive.UpdateAsync(sync, ct)) return false;
                if (sync.FailuresInARow >= FailuresInARow) return await EndAsync(sync.Run, ArchiveState.Failed, ct);
                read++;
                progress.Report("Archive", ++handled, counts.Total);
                if (clock.Now >= until)
                {
                    log.LogInformation("{Count} recipe pages handled, more to do", read);
                    return true;
                }
            }
        }
    }

    /// <summary>
    /// For recipes whose page is not read again, such as after a new layout. True: there is more to do.
    /// </summary>
    private async Task<bool> BuildMissingPdfsAsync(Guid run, DateTimeOffset until, CancellationToken ct)
    {
        var ids = await recipes.SourceIdsAsync(ct);
        for (var i = 0; i < ids.Count; i++)
        {
            if (await files.ExistsAsync(ids[i], RecipePdfs.FileName, ct)) continue;
            if (!IsCurrent(await archive.LoadAsync(ct), run)) return false;
            if (IsDiskFull()) return await EndAsync(run, ArchiveState.DiskFull, ct);

            try
            {
                if ((await recipes.FindAsync(ids[i], ct))?.Recipe is { } recipe) await pdfs.BuildAsync(recipe, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(e, "No PDF for recipe {Recipe}", ids[i]);
                _failed++;
            }

            progress.Report("PDF", i + 1, ids.Count);
            if (clock.Now >= until) return true;
        }

        return false;
    }

    private async Task ListAsync(CancellationToken ct)
    {
        var listed = await source.FetchArchiveAsync(ct);
        var known = (await archive.AllPagesAsync(ct)).ToDictionary(p => p.Page);
        var since = clock.Now.AddMonths(-options.Months);
        // what was read once is read again by a newer parser, however old
        var wanted = listed.Where(r => r.CreatedAt is not { } created || created >= since
            || known.GetValueOrDefault(r.Page)?.State == ArchivePageState.Done).ToList();
        var pages = wanted.Select(r => r.Page).ToHashSet();
        await archive.RemovePagesAsync(
            [.. known.Values.Where(p => p.State != ArchivePageState.Done && !pages.Contains(p.Page)).Select(p => p.Page)], ct);
        List<ArchivePage> changed =
        [
            .. wanted.Select(r => known.TryGetValue(r.Page, out var page)
                    ? page.ListedAgain(r, source.ParserVersion)
                    : new ArchivePage(r.Page, r.RecipeId, r.ChangedAt))
                .OfType<ArchivePage>(),
        ];
        await archive.SavePagesAsync(changed, ct);
        log.LogInformation("Sitemap: {Listed} recipes, {Changed} new or changed", wanted.Count, changed.Count);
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
            if (!await files.ExistsAsync(RecipeFolders.Of(stored.Recipe.Id, file.Name), file.Name, ct))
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
