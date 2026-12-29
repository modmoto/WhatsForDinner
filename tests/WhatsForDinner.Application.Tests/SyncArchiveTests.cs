using WhatsForDinner.Domain.Recipes;
using Microsoft.Extensions.Logging.Abstractions;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Application.Tests;

public class SyncArchiveTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly SyncWeekMenusTests.FakeSource _source = new();
    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryRecipeFiles _files = new();
    private readonly InMemoryArchiveRepository _archive = new();
    private readonly Queue _queue = new();
    private readonly SyncWeekMenusTests.FakeClock _clock = new() { Now = new DateTimeOffset(2026, 12, 30, 4, 0, 0, TimeSpan.Zero) };
    private readonly ArchiveOptions _options = new();

    private Task StartAsync() =>
        new StartArchiveSync(_archive, _files, _queue, _options, _clock).ExecuteAsync(Ct);

    private Task StopAsync() => new StopArchiveSync(_archive, _clock).ExecuteAsync(Ct);

    private Task RunAsync(Guid run) =>
        new SyncArchive(_source, _recipes, _files, new RecipeImport(_source, _recipes, _files, FakePrinter.Pdfs(_files)), FakePrinter.Pdfs(_files), _archive, _queue,
            _options, _clock, new SyncWeekMenusTests.NoProgress(), NullLogger<SyncArchive>.Instance).ExecuteAsync(run, Ct);

    private async Task RunAllAsync()
    {
        while (_queue.Runs.TryDequeue(out var run)) await RunAsync(run);
    }

    private void Listed(string id, DateTimeOffset? changed = null) =>
        _source.Archive.Add(new ArchiveRecipe(new Uri($"https://example.test/{id}"), id, changed));

    [Fact]
    public async Task Recipes_older_than_two_years_are_left_out_also_if_listed_before()
    {
        Listed("new", _clock.Now);
        Listed("old", _clock.Now);
        await _archive.SavePagesAsync([new ArchivePage(_source.Archive[1].Page, "old", _clock.Now)], Ct);
        _source.Archive[1] = _source.Archive[1] with { CreatedAt = _clock.Now.AddMonths(-25) };

        await StartAsync();
        await RunAsync(_archive.Sync.Run);

        Assert.Equal("new", Assert.Single(_archive.Pages).RecipeId);
    }

    [Fact]
    public async Task Reads_every_listed_recipe_after_a_start_only()
    {
        Listed("soup");
        Listed("pie");
        Listed("gone");
        await new ResumeArchiveSync(_archive, _queue).ExecuteAsync(Ct);
        Assert.Empty(_queue.Runs);

        await StartAsync();
        await RunAllAsync();

        Assert.Equal(ArchiveState.Done, _archive.Sync.State);
        Assert.Equal(new ArchiveCounts(3, 2, 0, 1), await _archive.CountAsync(Ct));
        Assert.Equal(2, _recipes.All.Count);
        Assert.Equal(4, _source.Downloads);
    }

    [Fact]
    public async Task A_start_makes_missing_pdfs_without_reading_the_pages_again()
    {
        Listed("soup");
        await StartAsync();
        await RunAllAsync();
        var id = Assert.Single(_recipes.All).Recipe.Id;
        await _files.DeleteAsync(id, RecipePdfs.FileName, Ct);
        var (pages, downloads) = (_source.Pages, _source.Downloads);

        await StartAsync();
        await RunAllAsync();

        Assert.True(await _files.ExistsAsync(id, RecipePdfs.FileName, Ct));
        Assert.Equal((pages, downloads), (_source.Pages, _source.Downloads));
    }

    [Fact]
    public async Task Stopping_ends_queued_work_and_a_new_start_goes_on()
    {
        Listed("soup");
        await StartAsync();
        await StopAsync();
        await RunAllAsync();
        Assert.Equal((ArchiveState.Stopped, 0), (_archive.Sync.State, _source.Pages));

        await StartAsync();
        await RunAllAsync();

        Assert.Equal((ArchiveState.Done, 1), (_archive.Sync.State, _source.Pages));
    }

    [Fact]
    public async Task A_second_start_reads_only_new_and_changed_recipes()
    {
        Listed("soup", _clock.Now.AddDays(-30));
        Listed("pie", _clock.Now.AddDays(-30));
        await StartAsync();
        await RunAllAsync();
        _source.Archive[1] = _source.Archive[1] with { ChangedAt = _clock.Now };
        Listed("stew");

        await StartAsync();
        await RunAllAsync();

        Assert.Equal((4, 2), (_source.Pages, _source.Lists));
    }

    [Fact]
    public async Task A_long_run_goes_on_in_parts_and_a_restart_resumes_it()
    {
        Listed("soup");
        Listed("pie");
        await StartAsync();
        var first = _queue.Runs.Peek();
        _clock.Step = SyncArchive.Slice;

        await RunAsync(_queue.Runs.Dequeue());
        Assert.Equal(1, _source.Pages);
        Assert.Equal(first, Assert.Single(_queue.Runs));

        await new ResumeArchiveSync(_archive, _queue).ExecuteAsync(Ct);
        await RunAsync(_queue.Runs.Dequeue()); // the old job: nothing to do any more
        Assert.Equal(1, _source.Pages);

        _clock.Step = TimeSpan.Zero;
        await RunAllAsync();
        Assert.Equal((ArchiveState.Done, 2), (_archive.Sync.State, _source.Pages));
    }

    [Fact]
    public async Task A_full_disk_stops_it()
    {
        Listed("soup");
        _files.Free = _options.KeepFreeBytes - 1;

        await StartAsync();

        Assert.Equal(ArchiveState.DiskFull, _archive.Sync.State);
        Assert.Empty(_queue.Runs);

        _files.Free = _options.KeepFreeBytes;
        await StartAsync();
        _files.Free = 0;
        await RunAllAsync();
        Assert.Equal((ArchiveState.DiskFull, 0), (_archive.Sync.State, _source.Pages));
    }

    [Fact]
    public async Task A_refusal_stops_it_and_leaves_the_page_open()
    {
        Listed("soup");
        _source.Refuses = "soup";

        await StartAsync();
        await RunAllAsync();

        Assert.Equal(ArchiveState.Refused, _archive.Sync.State);
        Assert.Equal(ArchivePageState.Pending, Assert.Single(_archive.Pages).State);
    }

    [Fact]
    public async Task Many_failures_in_a_row_stop_it()
    {
        for (var i = 0; i < 12; i++) Listed($"soup{i}");
        _source.Fails = true;

        await StartAsync();
        await RunAllAsync();

        Assert.Equal(ArchiveState.Failed, _archive.Sync.State);
        Assert.Equal(SyncArchive.FailuresInARow, (await _archive.CountAsync(Ct)).Failed);
    }

    private sealed class Queue : ISyncQueue
    {
        public Queue<Guid> Runs { get; } = new();

        public void RequestWeekMenuSync() => throw new NotSupportedException();

        public void RequestPriceSync(Guid householdId, IsoWeek week, IReadOnlyList<string> keys) { }

        public void RequestArchiveSync(Guid run) => Runs.Enqueue(run);
    }
}
