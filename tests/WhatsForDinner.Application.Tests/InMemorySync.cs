using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryRecipeRepository : IRecipeRepository
{
    private readonly Dictionary<Guid, SyncedRecipe> _recipes = [];

    public IReadOnlyCollection<SyncedRecipe> All => _recipes.Values;

    public Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Copy(_recipes.GetValueOrDefault(id)));

    public Task<IReadOnlyList<Recipe>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Recipe>>([.. _recipes.Values.Where(r => ids.Contains(r.Recipe.Id)).Select(r => Copy(r)!.Recipe)]);

    public Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default) =>
        Task.FromResult(Copy(
            _recipes.Values.FirstOrDefault(r => r.Recipe.Source == new HelloFreshSource(sourceRecipeId))));

    public Task<IReadOnlyList<Guid>> OutdatedAsync(int parserVersion, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
        [
            .. _recipes.Values.Where(r => r.Recipe.Source is HelloFreshSource { IsReplaced: false } && r.ParserVersion < parserVersion)
                .Select(r => r.Recipe.Id),
        ]);

    public Task<IReadOnlyList<Guid>> SourceIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            [.. _recipes.Values.Where(r => r.Recipe.Source is HelloFreshSource).Select(r => r.Recipe.Id)]);

    public int Browsed { get; private set; }

    public Task<IReadOnlyList<Recipe>> BrowsableAsync(CancellationToken ct = default)
    {
        Browsed++;
        return Task.FromResult<IReadOnlyList<Recipe>>(
        [
            .. _recipes.Values.Select(r => r.Recipe)
                .Where(r => r.Source is HelloFreshSource && r.Content.IsComplete),
        ]);
    }

    public Task<IReadOnlyList<Recipe>> OwnAsync(Guid householdId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Recipe>>(
        [
            .. _recipes.Values.Select(r => r.Recipe)
                .Where(r => r.Source is HouseholdSource own && own.HouseholdId == householdId),
        ]);

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        _recipes.Remove(id);
        return Task.CompletedTask;
    }

    public Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default)
    {
        var changed = !_recipes.TryGetValue(recipe.Recipe.Id, out var old) || Text(old) != Text(recipe);
        _recipes[recipe.Recipe.Id] = Copy(recipe)!;
        return Task.FromResult(changed);
    }

    public Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<IngredientName>>(
        [
            .. _recipes.Values.Where(r => r.Recipe.Source is HelloFreshSource)
                .SelectMany(r => r.Recipe.Content.Ingredients.Select(i => i.Name).Distinct())
                .CountBy(name => name)
                .Select(n => new IngredientName(n.Key, n.Value)),
        ]);

    // as a database does: changing a loaded recipe changes nothing stored
    private static SyncedRecipe? Copy(SyncedRecipe? r) =>
        r is null ? null : r with { Recipe = Recipe.Restore(r.Recipe.Id, r.Recipe.Source, r.Recipe.Content) };

    private static string Text(SyncedRecipe r)
    {
        var c = r.Recipe.Content;
        return string.Join('|', c.Name, c.Picture, c.Ingredients.Count, r.UpdatedAt,
            string.Join(',', c.Steps), string.Join(',', r.Files));
    }
}

internal sealed class InMemoryWeekMenuRepository : IWeekMenuRepository
{
    private readonly Dictionary<IsoWeek, WeekMenu> _menus = [];

    public WeekMenu this[int year, int week] => _menus[new IsoWeek(year, week)];

    public Task<IReadOnlyList<WeekMenu>> AllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WeekMenu>>([.. _menus.Values]);

    public Task<WeekMenu?> FindAsync(IsoWeek week, CancellationToken ct = default) =>
        Task.FromResult(_menus.GetValueOrDefault(week));

    public Task SaveAsync(WeekMenu menu, CancellationToken ct = default)
    {
        _menus[menu.Week] = menu with { Entries = [.. menu.Entries] };
        return Task.CompletedTask;
    }
}

internal sealed class InMemorySyncRunRepository : ISyncRunRepository
{
    public SyncRun? Run { get; private set; }

    public Task<SyncRun?> LatestAsync(CancellationToken ct = default) => Task.FromResult(Run);

    public Task SaveAsync(SyncRun run, CancellationToken ct = default)
    {
        Run = run;
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryRecipeFiles : IRecipeFiles
{
    private readonly HashSet<(Guid, string)> _files = [];

    public void Lose() => _files.Clear();

    public IReadOnlyCollection<(Guid, string)> All => _files;

    public Task DeleteAsync(Guid recipeId, string name, CancellationToken ct = default)
    {
        _files.Remove((recipeId, name));
        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(Guid recipeId, CancellationToken ct = default)
    {
        _files.RemoveWhere(f => f.Item1 == recipeId);
        return Task.CompletedTask;
    }

    public long Free { get; set; } = 100_000_000_000;

    public long FreeBytes() => Free;

    public Task SaveAsync(Guid recipeId, string name, Stream content, CancellationToken ct = default)
    {
        _files.Add((recipeId, name));
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(Guid recipeId, string name, CancellationToken ct = default) =>
        Task.FromResult(_files.Contains((recipeId, name)));

    public Task<Stream?> OpenReadAsync(Guid recipeId, string name, CancellationToken ct = default) =>
        Task.FromResult<Stream?>(_files.Contains((recipeId, name)) ? new MemoryStream() : null);
}

internal sealed class InMemoryArchiveRepository : IArchiveRepository
{
    private readonly Dictionary<Uri, ArchivePage> _pages = [];

    public ArchiveSync Sync { get; private set; } = ArchiveSync.None;

    public IReadOnlyCollection<ArchivePage> Pages => _pages.Values;

    public Task<ArchiveSync> LoadAsync(CancellationToken ct = default) => Task.FromResult(Sync);

    public Task SaveAsync(ArchiveSync sync, CancellationToken ct = default)
    {
        Sync = sync;
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(ArchiveSync sync, CancellationToken ct = default)
    {
        if (Sync.Run != sync.Run || Sync.State != ArchiveState.Running) return Task.FromResult(false);
        Sync = sync;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<ArchivePage>> AllPagesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ArchivePage>>([.. _pages.Values]);

    public Task SavePagesAsync(IReadOnlyList<ArchivePage> pages, CancellationToken ct = default)
    {
        foreach (var page in pages) _pages[page.Page] = page;
        return Task.CompletedTask;
    }

    public Task RemovePagesAsync(IReadOnlyList<Uri> pages, CancellationToken ct = default)
    {
        foreach (var page in pages) _pages.Remove(page);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ArchivePage>> PendingAsync(int count, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ArchivePage>>(
            [
                .. _pages.Values.Where(p => p.State == ArchivePageState.Pending)
                    .OrderByDescending(p => p.ChangedAt).ThenBy(p => p.Page.AbsoluteUri).Take(count),
            ]);

    public Task<ArchiveCounts> CountAsync(CancellationToken ct = default) =>
        Task.FromResult(new ArchiveCounts(_pages.Count, _pages.Values.Count(p => p.State == ArchivePageState.Done),
            _pages.Values.Count(p => p.State == ArchivePageState.Failed),
            _pages.Values.Count(p => p.State == ArchivePageState.Gone)));
}

internal sealed class FakePrinter : IBookletPrinter
{
    public static RecipePdfs Pdfs(IRecipeFiles files) => new(files, new FakePrinter(), new InMemoryIngredientRepository());

    public byte[] Print(Booklet booklet) => [1];

    public byte[] PrintRecipe(RecipeSheet sheet) => [1];
}
