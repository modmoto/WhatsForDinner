using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>
/// Reads the menus of the next two weeks and the recipes of their dishes. A run picks up where the last
/// one ended: a recipe page is read again only after a week, when a file is missing or when an older parser read it.
/// The last also holds for dishes of earlier menus. Runs in the sync process.
/// </summary>
public sealed class SyncWeekMenus(
    IRecipeSource source,
    IRecipeRepository recipes,
    IWeekMenuRepository menus,
    IRecipeFiles files,
    RecipeImport import,
    ISyncRunRepository runs,
    IClock clock,
    IJobProgress progress,
    ILogger<SyncWeekMenus> log)
{
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(7);
    public const int MostWeeks = 2;
    public const int FailuresInARow = 10;
    private const int NamedFailures = 10;

    private SyncRun _run = null!;
    private int _inARow;
    private readonly HashSet<Uri> _asked = [];

    public async Task<SyncRun> ExecuteAsync(CancellationToken ct = default)
    {
        _run = new SyncRun(clock.Now);
        _inARow = 0;
        _asked.Clear();
        await runs.SaveAsync(_run, ct);
        log.LogInformation("Sync started");
        try
        {
            await ReadWeeksAsync(ct);
            await ReadOutdatedAsync(ct);
            _run = _run with
            {
                State = _run.Weeks > 0 ? SyncState.Done : SyncState.Failed,
                Problem = _run.Failures > 0 ? $"{_run.Failures} failed: {string.Join(", ", _run.Failed)}"
                    : _run.Weeks == 0 ? "No weekly menu found."
                    : null,
            };
        }
        catch (SourceRefusedException e)
        {
            log.LogWarning("Sync stopped: {Reason}", e.Message);
            _run = _run with { State = SyncState.Refused, Problem = e.Message };
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogError(e, "Sync stopped");
            _run = _run with { State = SyncState.Failed, Problem = $"{e.Message} {e.InnerException?.Message}".TrimEnd() };
        }

        _run = _run with { FinishedAt = clock.Now };
        await runs.SaveAsync(_run, ct);
        log.LogInformation("Sync ended: {State}, {Weeks} weeks, {Dishes} dishes, {Pages} pages read, {Failures} failures",
            _run.State, _run.Weeks, _run.Dishes, _run.PagesRead, _run.Failures);
        return _run;
    }

    private async Task ReadWeeksAsync(CancellationToken ct)
    {
        var known = (await menus.AllAsync(ct))
            .SelectMany(m => m.Entries)
            .GroupBy(e => e.DishId)
            .ToDictionary(g => g.Key, g => g.MaxBy(e => e.FetchedAt)!);
        var week = IsoWeek.Of(clock.Now).Next();

        for (var i = 0; i < MostWeeks; i++, week = week.Next())
        {
            IReadOnlyList<MenuDish>? dishes = null;
            await TryAsync($"Menü {week}", async () => dishes = await source.FetchMenuAsync(week.Year, week.Week, ct), ct);
            if (dishes is null) continue;
            // an empty answer never replaces a stored menu
            if (dishes.Count == 0) break;

            log.LogInformation("Menu {Week}: {Dishes} dishes", week, dishes.Count);
            var entries = dishes.Select(dish => EntryFor(dish, known)).ToArray();
            await menus.SaveAsync(new WeekMenu(week, entries), ct);
            _run = _run with { Weeks = _run.Weeks + 1, Dishes = _run.Dishes + entries.Length };
            await runs.SaveAsync(_run, ct);

            for (var dish = 0; dish < entries.Length; dish++)
            {
                var entry = entries[dish];
                // another week of this run may just have read it
                if (known.TryGetValue(entry.DishId, out var read) && read.Page == entry.Page)
                    entry = read with { IsNew = entry.IsNew };
                if (await IsDueAsync(entry, ct))
                    await TryAsync(entry.DishName, async () => entry = await ReadRecipeAsync(entry, ct), ct);
                progress.Report($"Menu {week}", dish + 1, entries.Length);
                if (entry == entries[dish]) continue;

                entries[dish] = known[entry.DishId] = entry;
                await menus.SaveAsync(new WeekMenu(week, entries), ct);
                await runs.SaveAsync(_run, ct);
            }
        }
    }

    /// <summary>Recipes no coming menu names any more, but which can still be proposed or be in a week.</summary>
    private async Task ReadOutdatedAsync(CancellationToken ct)
    {
        var outdated = (await recipes.OutdatedAsync(source.ParserVersion, ct)).ToHashSet();
        if (outdated.Count == 0) return;

        foreach (var menu in (await menus.AllAsync(ct)).OrderByDescending(m => (m.Week.Year, m.Week.Week)))
        {
            var entries = menu.Entries.ToArray();
            for (var dish = 0; dish < entries.Length; dish++)
            {
                var entry = entries[dish];
                if (entry.RecipeId is not { } id || !outdated.Remove(id) || _asked.Contains(entry.Page)) continue;
                await TryAsync(entry.DishName, async () => entry = await ReadRecipeAsync(entry, ct), ct);
                if (entry == entries[dish]) continue;

                entries[dish] = entry;
                await menus.SaveAsync(new WeekMenu(menu.Week, entries), ct);
                await runs.SaveAsync(_run, ct);
            }
        }
    }

    private static MenuEntry EntryFor(MenuDish dish, Dictionary<string, MenuEntry> known)
    {
        if (!known.TryGetValue(dish.RecipeId, out var entry))
            return new MenuEntry(dish.RecipeId, dish.Name, dish.Page, null, null) { IsNew = dish.IsNew };
        return entry with
        {
            DishName = dish.Name,
            IsNew = dish.IsNew,
            Page = dish.Page,
            FetchedAt = entry.Page == dish.Page ? entry.FetchedAt : null,
        };
    }

    private async Task<bool> IsDueAsync(MenuEntry entry, CancellationToken ct)
    {
        if (entry.RecipeId is not { } id || entry.FetchedAt is not { } fetched || clock.Now - fetched >= RefreshAfter)
            return true;
        if (await recipes.FindAsync(id, ct) is not { } stored || stored.ParserVersion < source.ParserVersion) return true;

        foreach (var file in stored.Files)
            if (!await files.ExistsAsync(RecipeFolders.Of(id, file.Name), file.Name, ct))
                return true;
        return false;
    }

    private async Task<MenuEntry> ReadRecipeAsync(MenuEntry entry, CancellationToken ct)
    {
        _asked.Add(entry.Page);
        var page = await source.FetchRecipeAsync(entry.Page, ct);
        // a menu can name a dish before its page is published: no failure, the next run asks again
        if (page is null)
        {
            log.LogInformation("No recipe yet at {Page}", entry.Page);
            return entry;
        }

        _run = _run with { PagesRead = _run.PagesRead + 1 };

        var imported = await import.StoreAsync(page, () => _run = _run with { NewRecipes = _run.NewRecipes + 1 }, ct);
        if (imported.IsChanged) _run = _run with { ChangedRecipes = _run.ChangedRecipes + 1 };

        return entry with { RecipeId = imported.Id, FetchedAt = clock.Now };
    }

    /// <summary>One failure does not stop the run, many in a row do: then the source has probably changed.</summary>
    private async Task TryAsync(string what, Func<Task> action, CancellationToken ct)
    {
        try
        {
            await action();
            _inARow = 0;
        }
        catch (Exception e) when (e is not SourceRefusedException && !ct.IsCancellationRequested)
        {
            log.LogWarning(e, "Sync failed for {What}", what);
            _run = _run with
            {
                Failures = _run.Failures + 1,
                Failed = _run.Failed.Count < NamedFailures ? [.. _run.Failed, what] : _run.Failed,
            };
            await runs.SaveAsync(_run, ct);
            if (++_inARow >= FailuresInARow) throw new InvalidOperationException("Too many failures in a row.", e);
        }
    }
}
