using Hangfire;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Sync;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.UseCases;

// Separate process: pulls external data into our database with Hangfire. The API only enqueues.
var builder = WebApplication.CreateBuilder(args);

var mongo = builder.Configuration.GetSection("Mongo").Get<MongoOptions>() ?? new MongoOptions();
builder.Services
    .AddApplication()
    .AddSync()
    .AddSingleton<IGreetingSource, FakeGreetingSource>()
    .AddMongo(mongo)
    .AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions())
    .AddMongoSyncQueue(mongo);

builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>()));
// one worker: requests to external systems stay sequential
builder.Services.AddHangfireServer(o => o.WorkerCount = 1);

var app = builder.Build();
await app.Services.EnsureMongoIndexesAsync();

// daily at 04:00 UTC
app.Services.GetRequiredService<IRecurringJobManager>()
    .AddOrUpdate<SyncGreetings>("sync-greetings", s => s.ExecuteAsync(CancellationToken.None), Cron.Daily(4));

// and once right after a deployment, so a new or wiped database has data at once
if (!app.Environment.IsDevelopment())
    app.Services.GetRequiredService<ISyncQueue>().RequestGreetingSync();

// Dashboard: local requests only (Hangfire default)
app.MapHangfireDashboard("/hangfire");

app.MapGet("/", () => Results.Text("""
    WhatsForDinner Sync
    POST /sync       – sync now
    GET  /hangfire   – jobs
    """));

app.MapPost("/sync", (RequestGreetingSync request) =>
{
    request.Execute();
    return Results.Accepted();
});

app.Run();
