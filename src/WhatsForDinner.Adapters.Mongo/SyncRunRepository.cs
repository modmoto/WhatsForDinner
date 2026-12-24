using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class SyncRunDoc
{
    public string Id { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public SyncState State { get; set; }
    public int Weeks { get; set; }
    public int Dishes { get; set; }
    public int PagesRead { get; set; }
    public int NewRecipes { get; set; }
    public int ChangedRecipes { get; set; }
    public int Failures { get; set; }
    public List<string> Failed { get; set; } = [];
}

internal sealed class SyncRunRepository(MongoContext context) : ISyncRunRepository
{
    private const string WeekMenus = "week-menus";

    public async Task<SyncRun?> LatestAsync(CancellationToken ct = default)
    {
        var d = await context.SyncRuns.Find(d => d.Id == WeekMenus).FirstOrDefaultAsync(ct);
        return d is null
            ? null
            : new SyncRun(d.StartedAt)
            {
                FinishedAt = d.FinishedAt,
                State = d.State,
                Weeks = d.Weeks,
                Dishes = d.Dishes,
                PagesRead = d.PagesRead,
                NewRecipes = d.NewRecipes,
                ChangedRecipes = d.ChangedRecipes,
                Failures = d.Failures,
                Failed = d.Failed,
            };
    }

    public Task SaveAsync(SyncRun run, CancellationToken ct = default) =>
        context.SyncRuns.ReplaceOneAsync(
            d => d.Id == WeekMenus,
            new SyncRunDoc
            {
                Id = WeekMenus,
                StartedAt = run.StartedAt,
                FinishedAt = run.FinishedAt,
                State = run.State,
                Weeks = run.Weeks,
                Dishes = run.Dishes,
                PagesRead = run.PagesRead,
                NewRecipes = run.NewRecipes,
                ChangedRecipes = run.ChangedRecipes,
                Failures = run.Failures,
                Failed = [.. run.Failed],
            },
            new ReplaceOptions { IsUpsert = true },
            ct);
}
