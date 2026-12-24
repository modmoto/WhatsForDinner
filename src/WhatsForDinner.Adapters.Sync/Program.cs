using Hangfire;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.HelloFresh;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Mongo.Jobs;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Recipes;

// Separate process: pulls external data into our database with Hangfire. The API only enqueues.
var builder = WebApplication.CreateBuilder(args);

var mongo = builder.Configuration.GetSection("Mongo").Get<MongoOptions>() ?? new MongoOptions();
builder.Services
    .AddApplication()
    .AddSync()
    .AddHelloFresh()
    .AddIngredients()
    .AddMongo(mongo)
    .AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions())
    .AddMongoSyncQueue(mongo);

builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>()));
// one worker: requests to external systems stay sequential
builder.Services.AddHangfireServer(o => o.WorkerCount = 1);

var app = builder.Build();
await app.Services.EnsureMongoIndexesAsync();

// daily at 04:00 UTC
var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
jobs.RemoveIfExists("sync-greetings"); // of the removed example, still in existing databases
jobs.AddOrUpdate<WeekMenuSyncJob>(WeekMenuSyncJob.Id, j => j.RunAsync(CancellationToken.None), Cron.Daily(4));

// and at a start if the last run is old, unfinished or missing, so a new or wiped database has data at once
if (!app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<RequestWeekMenuSync>().ExecuteIfDueAsync();
}

// Dashboard: local requests only (Hangfire default)
app.MapHangfireDashboard("/hangfire");

app.MapGet("/", () => Results.Text("""
    WhatsForDinner Sync
    POST /sync       – sync now
    GET  /hangfire   – jobs
    """));

app.MapPost("/sync", (RequestWeekMenuSync request) =>
{
    request.Execute();
    return Results.Accepted();
});

app.Run();
