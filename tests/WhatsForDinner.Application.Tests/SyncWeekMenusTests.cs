using Microsoft.Extensions.Logging.Abstractions;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class SyncWeekMenusTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeSource _source = new();
    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryWeekMenuRepository _menus = new();
    private readonly InMemoryRecipeFiles _files = new();
    private readonly InMemorySyncRunRepository _runs = new();
    private readonly FakeClock _clock = new() { Now = new DateTimeOffset(2026, 12, 23, 4, 0, 0, TimeSpan.Zero) };

    private Task<SyncRun> SyncAsync() =>
        new SyncWeekMenus(_source, _recipes, _menus, _files, new RecipeImport(_source, _recipes, _files, FakePrinter.Pdfs(_files)), _runs, _clock, new NoProgress(), NullLogger<SyncWeekMenus>.Instance)
            .ExecuteAsync(Ct);

    [Fact]
    public async Task Stores_the_next_two_weeks_with_their_recipes()
    {
        _source.Week(2026, 53, "soup");
        _source.Week(2027, 1, "pie");

        var run = await SyncAsync();

        Assert.Equal((SyncState.Done, 2, 2, 2), (run.State, run.Weeks, run.Dishes, run.NewRecipes));
        var entry = Assert.Single(_menus[2027, 1].Entries);
        var recipe = (await _recipes.FindAsync(entry.RecipeId!.Value, Ct))!.Recipe;
        Assert.Equal(("pie", "picture.jpg"), (recipe.Content.Name, recipe.Content.Picture));
    }

    [Fact]
    public async Task Dishes_that_lead_to_the_same_version_share_one_recipe()
    {
        _source.Week(2026, 53, "soup", "soup-thermomix");
        _source.Versions["soup"] = "soup-thermomix";

        await SyncAsync();

        var entries = _menus[2026, 53].Entries;
        Assert.Equal(["soup", "soup-thermomix"], entries.Select(e => e.DishId));
        Assert.Equal(entries[0].RecipeId, entries[1].RecipeId);
        Assert.Single(_recipes.All);
        Assert.Equal(2, _source.Downloads);
    }

    [Fact]
    public async Task A_second_run_reads_no_page_again()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();

        var run = await SyncAsync();

        Assert.Equal((1, 2), (_source.Pages, _source.Downloads));
        Assert.Equal((0, 0, 0), (run.PagesRead, run.NewRecipes, run.ChangedRecipes));
    }

    [Fact]
    public async Task A_week_later_a_change_is_taken_over_and_the_recipe_keeps_its_id()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        var id = Assert.Single(_recipes.All).Recipe.Id;
        _clock.Now += SyncWeekMenus.RefreshAfter;
        _source.Week(2027, 1, "soup");
        _source.Names["soup"] = "Better Soup";

        var run = await SyncAsync();

        var recipe = Assert.Single(_recipes.All).Recipe;
        Assert.Equal((id, "Better Soup"), (recipe.Id, recipe.Content.Name));
        Assert.Equal((0, 1), (run.NewRecipes, run.ChangedRecipes));
        Assert.Equal(2, _source.Downloads);
    }

    [Fact]
    public async Task Other_ingredients_make_a_new_recipe_and_keep_the_old_one()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        var old = Assert.Single(_recipes.All).Recipe.Id;
        _clock.Now += SyncWeekMenus.RefreshAfter;
        _source.Week(2027, 1, "soup");
        _source.Ingredient = "Water";

        await SyncAsync();

        Assert.Equal(2, _recipes.All.Count);
        var entry = Assert.Single(_menus[2027, 1].Entries);
        Assert.NotEqual(old, entry.RecipeId);
        Assert.Equal("Salt", (await _recipes.FindAsync(old, Ct))!.Recipe.Content.Ingredients[0].Name);
    }

    [Fact]
    public async Task A_newer_parser_reads_a_page_again_at_once_but_no_file()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        _source.ParserVersion = 2;

        await SyncAsync();
        await SyncAsync();

        Assert.Equal((2, 2), (_source.Pages, _source.Downloads));
        Assert.Equal(2, Assert.Single(_recipes.All).ParserVersion);
    }

    [Fact]
    public async Task A_newer_parser_also_reads_the_dishes_of_earlier_menus_once()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        _clock.Now += TimeSpan.FromDays(7);
        _source.Menus.Clear();
        _source.Week(2027, 1, "pie");
        _source.ParserVersion = 2;

        await SyncAsync();
        await SyncAsync();

        Assert.Equal(3, _source.Pages);
        Assert.All(_recipes.All, r => Assert.Equal(2, r.ParserVersion));
    }

    [Fact]
    public async Task An_outdated_recipe_that_cannot_be_read_is_asked_once_per_run()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        _source.ParserVersion = 2;
        _source.WithoutIngredients = true;

        var run = await SyncAsync();

        Assert.Equal((2, 1), (_source.Pages, run.Failures));
        Assert.Equal(1, Assert.Single(_recipes.All).ParserVersion);
    }

    [Fact]
    public async Task A_lost_file_is_loaded_again()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        _files.Lose();

        await SyncAsync();

        Assert.Equal(4, _source.Downloads);
    }

    [Fact]
    public async Task A_file_the_source_does_not_have_is_not_named()
    {
        _source.Week(2026, 53, "soup");
        _source.WithoutCard = true;

        await SyncAsync();

        var stored = Assert.Single(_recipes.All);
        Assert.Equal("picture.jpg", Assert.Single(stored.Files).Name);
    }

    [Fact]
    public async Task A_page_that_lost_its_ingredients_changes_nothing()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();
        _clock.Now += SyncWeekMenus.RefreshAfter;
        _source.Week(2027, 1, "soup");
        _source.WithoutIngredients = true;

        var run = await SyncAsync();

        Assert.Single(Assert.Single(_recipes.All).Recipe.Content.Ingredients);
        Assert.Equal(["soup"], run.Failed);
        Assert.Equal("1 failed: soup", run.Problem);
    }

    [Fact]
    public async Task An_empty_or_unreadable_menu_keeps_the_stored_one()
    {
        _source.Week(2026, 53, "soup");
        await SyncAsync();

        _source.Menus.Clear();
        var empty = await SyncAsync();
        _source.BrokenMenus = true;
        var broken = await SyncAsync();

        Assert.Single(_menus[2026, 53].Entries);
        Assert.Equal((SyncState.Failed, SyncState.Failed), (empty.State, broken.State));
        Assert.True(broken.Failures > 0);
    }

    [Fact]
    public async Task A_refusal_stops_the_run_at_once()
    {
        _source.Week(2026, 53, "soup", "pie", "salad");
        _source.Refuses = "pie";

        var run = await SyncAsync();

        Assert.Equal((SyncState.Refused, 0), (run.State, run.Failures));
        Assert.Equal("429", run.Problem);
        Assert.Equal(2, _source.Pages);
        Assert.Equal(run, _runs.Run);
    }

    [Fact]
    public async Task Dishes_without_a_published_page_are_no_failure()
    {
        _source.Week(2026, 53, [.. Enumerable.Range(1, 20).Select(i => $"gone-{i}"), "soup"]);

        var run = await SyncAsync();

        Assert.Equal((SyncState.Done, 0, 1), (run.State, run.Failures, run.PagesRead));
        Assert.Null(_menus[2026, 53].Entries[0].RecipeId);
    }

    [Fact]
    public async Task Only_the_next_two_weeks_are_read()
    {
        foreach (var week in new[] { (2026, 52), (2026, 53), (2027, 1), (2027, 2) })
            _source.Week(week.Item1, week.Item2, "soup");

        var run = await SyncAsync();

        Assert.Equal(2, run.Weeks);
        Assert.Equal((null, null), (await _menus.FindAsync(new IsoWeek(2026, 52), Ct), await _menus.FindAsync(new IsoWeek(2027, 2), Ct)));
    }

    [Fact]
    public async Task Many_failures_in_a_row_stop_the_run()
    {
        _source.Week(2026, 53, [.. Enumerable.Range(1, 20).Select(i => $"dish-{i}")]);
        _source.Fails = true;

        var run = await SyncAsync();

        Assert.Equal((SyncState.Failed, SyncWeekMenus.FailuresInARow), (run.State, run.Failures));
    }

    [Theory]
    [InlineData(null, 0, true)]
    [InlineData(SyncState.Done, 1, false)]
    [InlineData(SyncState.Refused, 11, false)]
    [InlineData(SyncState.Done, 12, true)]
    [InlineData(SyncState.Running, 1, true)]
    public async Task A_start_asks_only_when_a_run_is_due(SyncState? last, int hoursAgo, bool asks)
    {
        if (last is { } state)
            await _runs.SaveAsync(new SyncRun(_clock.Now.AddHours(-hoursAgo)) { State = state }, Ct);
        var queue = new FakeQueue();

        await new RequestWeekMenuSync(queue, _runs, _clock).ExecuteIfDueAsync(Ct);

        Assert.Equal(asks ? 1 : 0, queue.Requests);
    }

    internal sealed class NoProgress : IJobProgress
    {
        public void Report(string what, int done, int total) { }
    }

    internal sealed class FakeClock : IClock
    {
        private DateTimeOffset _now;

        /// <summary>How much time passes with every look at the clock.</summary>
        public TimeSpan Step { get; set; }

        public DateTimeOffset Now
        {
            get => _now += Step;
            set => _now = value;
        }
    }

    private sealed class FakeQueue : ISyncQueue
    {
        public int Requests { get; private set; }

        public void RequestPriceSync(Guid householdId, IsoWeek week, IReadOnlyList<string> keys) { }

        public void RequestArchiveSync(Guid run) => throw new NotSupportedException();

        public void RequestWeekMenuSync() => Requests++;
    }

    /// <summary>Each dish's page address ends with its id. Ids starting with "gone" have no page.</summary>
    internal sealed class FakeSource : IRecipeSource
    {
        public Dictionary<(int, int), string[]> Menus { get; } = [];
        public Dictionary<string, string> Versions { get; } = [];
        public Dictionary<string, string> Names { get; } = [];
        public int ParserVersion { get; set; } = 1;
        public bool BrokenMenus { get; set; }
        public bool WithoutCard { get; set; }
        public bool WithoutIngredients { get; set; }
        public string Ingredient { get; set; } = "Salt";
        public string? Refuses { get; set; }
        public bool Fails { get; set; }
        public int Pages { get; private set; }
        public int Downloads { get; private set; }

        public List<ArchiveRecipe> Archive { get; } = [];
        public int Lists { get; private set; }

        public Task<IReadOnlyList<ArchiveRecipe>> FetchArchiveAsync(CancellationToken ct = default)
        {
            Lists++;
            return Task.FromResult<IReadOnlyList<ArchiveRecipe>>([.. Archive]);
        }

        public void Week(int year, int week, params string[] dishes) => Menus[(year, week)] = dishes;

        public Task<IReadOnlyList<MenuDish>> FetchMenuAsync(int year, int week, CancellationToken ct = default) =>
            BrokenMenus
                ? throw new InvalidDataException("unknown format")
                : Task.FromResult<IReadOnlyList<MenuDish>>(
                [
                    .. Menus.GetValueOrDefault((year, week), [])
                        .Select(d => new MenuDish(d, d, new Uri($"https://example.test/{d}"))),
                ]);

        public Task<SourceRecipe?> FetchRecipeAsync(Uri page, CancellationToken ct = default)
        {
            Pages++;
            var id = page.Segments[^1];
            if (Fails) throw new HttpRequestException("500");
            if (id == Refuses) throw new SourceRefusedException("429");
            if (id.StartsWith("gone")) return Task.FromResult<SourceRecipe?>(null);

            id = Versions.GetValueOrDefault(id, id);
            var content = new RecipeContent(Names.GetValueOrDefault(id, id))
            {
                Picture = "picture.jpg",
                Ingredients = WithoutIngredients ? [] : [new RecipeIngredient(Ingredient, new Dictionary<int, Amount>())],
            };
            SourceFile[] files =
            [
                new("picture.jpg", new Uri($"https://example.test/{id}.jpg")),
                new("card.pdf", new Uri($"https://example.test/{id}.pdf")),
            ];
            return Task.FromResult<SourceRecipe?>(new SourceRecipe(id, content, files, null));
        }

        public Task<Stream?> OpenFileAsync(Uri url, CancellationToken ct = default)
        {
            if (WithoutCard && url.AbsolutePath.EndsWith(".pdf")) return Task.FromResult<Stream?>(null);
            Downloads++;
            return Task.FromResult<Stream?>(new MemoryStream([1]));
        }
    }
}
