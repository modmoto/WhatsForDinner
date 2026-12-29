using Hangfire;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Mongo.Jobs;
using WhatsForDinner.Adapters.Sync;
using WhatsForDinner.Adapters.WebPush;
using WhatsForDinner.Application.Recipes;

// Separate process: pulls external data into our database with Hangfire. The API only enqueues.
var builder = WebApplication.CreateBuilder(args);

builder.AddSyncServices();

var app = builder.Build();
await app.Services.EnsureMongoIndexesAsync();

// daily at 04:00 UTC
var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
jobs.RemoveIfExists("sync-greetings"); // of the removed example, still in existing databases
jobs.AddOrUpdate<WeekMenuSyncJob>(WeekMenuSyncJob.Id, j => j.RunAsync(CancellationToken.None), Cron.Daily(4));

// daily, before the household gets up
jobs.AddOrUpdate<PriceSyncJob>(PriceSyncJob.Id, j => j.RunAsync(CancellationToken.None), Cron.Daily(3));

// each day in the evening, when the household can think about dinner
if (app.Services.GetRequiredService<WebPushOptions>().IsConfigured)
    jobs.AddOrUpdate<WeekReminderJob>(WeekReminderJob.Id, j => j.RunAsync(CancellationToken.None), Cron.Daily(17),
        new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin") });
else
    jobs.RemoveIfExists(WeekReminderJob.Id);

// and at a start if the last run is old, unfinished or missing, so a new or wiped database has data at once
if (!app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<RequestWeekMenuSync>().ExecuteIfDueAsync();
    // prices that are still fresh are not asked for again
    jobs.Trigger(PriceSyncJob.Id);
}

// an archive sync that was running goes on; it is never started here
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<ResumeArchiveSync>().ExecuteAsync();

// Dashboard: local requests only (Hangfire default)
app.MapHangfireDashboard("/hangfire");

app.MapGet("/", () => Results.Text("""
    Whats For Dinner Sync
    POST /sync       – sync now
    GET  /hangfire   – jobs
    """));

app.MapPost("/sync", (RequestWeekMenuSync request) =>
{
    request.Execute();
    return Results.Accepted();
});

app.Run();
