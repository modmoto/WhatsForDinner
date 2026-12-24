using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>
/// Reads the menus of the current and the coming weeks and the recipes of their dishes. A run picks up where the last
/// one ended: a recipe page is read again only after a week, when a file is missing or when an older parser read it.
/// The last also holds for dishes of earlier menus. Runs in the sync process.
/// </summary>
public sealed class SyncWeekMenus(
    IRecipeSource source,
    IRecipeRepository recipes,
    IWeekMenuRepository menus,
    IRecipeFiles files,
    ISyncRunRepository runs,
    IClock clock,
    ILogger<SyncWeekMenus> log)
{
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(7);
    public const int MostWeeks = 9;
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
        try
        {
            await ReadWeeksAsync(ct);
            await ReadOutdatedAsync(ct);
            _run = _run with { State = _run.Weeks > 0 ? SyncState.Done : SyncState.Failed };
        }
        catch (SourceRefusedException e)
        {
            log.LogWarning("Sync stopped: {Reason}", e.Message);
            _run = _run with { State = SyncState.Refused };
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogError(e, "Sync stopped");
            _run = _run with { State = SyncState.Failed };
        }

        _run = _run with { FinishedAt = clock.Now };
        await runs.SaveAsync(_run, ct);
        return _run;
    }

    private async Task ReadWeeksAsync(CancellationToken ct)
    {
        var known = (await menus.AllAsync(ct))
            .SelectMany(m => m.Entries)
            .GroupBy(e => e.DishId)
            .ToDictionary(g => g.Key, g => g.MaxBy(e => e.FetchedAt)!);
        var week = IsoWeek.Of(clock.Now);

        for (var i = 0; i < MostWeeks; i++, week = week.Next())
        {
            IReadOnlyList<MenuDish>? dishes = null;
            await TryAsync($"Menü {week}", async () => dishes = await source.FetchMenuAsync(week.Year, week.Week, ct), ct);
            if (dishes is null) continue;
            // an empty answer never replaces a stored menu
            if (dishes.Count == 0) break;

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
            if (!await files.ExistsAsync(id, file.Name, ct))
                return true;
        return false;
    }

    private async Task<MenuEntry> ReadRecipeAsync(MenuEntry entry, CancellationToken ct)
    {
        _asked.Add(entry.Page);
        var page = await source.FetchRecipeAsync(entry.Page, ct)
            ?? throw new InvalidDataException($"No recipe at {entry.Page}");
        _run = _run with { PagesRead = _run.PagesRead + 1 };

        var stored = await recipes.FindBySourceAsync(page.RecipeId, ct);
        if (stored is not null && page.Content.HasLost(stored.Recipe.Content))
            throw new InvalidDataException($"The page has less than what is stored: {entry.Page}");

        var recipe = stored?.Recipe;
        if (recipe is null)
        {
            // stored before the downloads, so the files belong to the same recipe if one of them fails
            recipe = Recipe.Create(new HelloFreshSource(page.RecipeId), page.Content.WithFilesOnly(new HashSet<string>()));
            await recipes.SaveAsync(new SyncedRecipe(recipe, null, []), ct);
            _run = _run with { NewRecipes = _run.NewRecipes + 1 };
        }

        var there = await DownloadAsync(recipe.Id, page, stored, ct);
        recipe.Change(page.Content.WithFilesOnly(there.Select(f => f.Name).ToHashSet()));
        var changed = await recipes.SaveAsync(new SyncedRecipe(recipe, page.UpdatedAt, there, source.ParserVersion), ct);
        if (changed && stored is not null) _run = _run with { ChangedRecipes = _run.ChangedRecipes + 1 };

        return entry with { RecipeId = recipe.Id, FetchedAt = clock.Now };
    }

    /// <summary>Loads what is new, changed or gone, and returns the files that are there afterwards.</summary>
    private async Task<IReadOnlyList<SourceFile>> DownloadAsync(
        Guid recipeId, SourceRecipe page, SyncedRecipe? stored, CancellationToken ct)
    {
        var there = new List<SourceFile>();
        foreach (var file in page.Files)
        {
            var unchanged = stored is not null && stored.UpdatedAt == page.UpdatedAt && stored.Files.Contains(file);
            if (!unchanged || !await files.ExistsAsync(recipeId, file.Name, ct))
            {
                await using var content = await source.OpenFileAsync(file.Url, ct);
                if (content is not null) await files.SaveAsync(recipeId, file.Name, content, ct);
            }

            if (await files.ExistsAsync(recipeId, file.Name, ct)) there.Add(file);
        }

        return there;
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
