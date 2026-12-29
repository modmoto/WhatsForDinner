using Hangfire;
using Hangfire.Mongo;
using Hangfire.Mongo.Migration.Strategies;
using Hangfire.Mongo.Migration.Strategies.Backup;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using WhatsForDinner.Application.Notifications;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Prices;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Mongo.Jobs;

/// <summary>Hangfire jobs live in our Mongo database (collections prefixed "hangfire"). API and sync process share it.</summary>
internal static class MongoJobStorage
{
    public static MongoStorage Create(MongoOptions options) =>
        new(new MongoClient(options.ConnectionString), options.Database, new MongoStorageOptions
        {
            Prefix = "hangfire",
            MigrationOptions = new MongoMigrationOptions
            {
                MigrationStrategy = new StartOverMigrationStrategy(),
                BackupStrategy = new NoneMongoBackupStrategy(),
            },
            // works on a single mongod too (change streams need a replica set)
            CheckQueuedJobsStrategy = CheckQueuedJobsStrategy.TailNotificationsCollection,
        });
}

/// <summary>
/// A run with a problem ends as a failed job, so the dashboard shows it. Never retried by Hangfire: a run records its
/// outcome itself, and the next one picks up where it ended.
/// </summary>
public sealed class WeekMenuSyncJob(SyncWeekMenus sync)
{
    public const string Id = "sync-week-menus";

    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken ct)
    {
        if ((await sync.ExecuteAsync(ct)).Problem is { } problem) throw new SyncFailedException(problem);
    }
}

/// <summary>One part of the archive sync; it enqueues the next one itself, so other jobs get their turn between.</summary>
public sealed class ArchiveSyncJob(SyncArchive sync)
{
    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(Guid run, CancellationToken ct)
    {
        if (await sync.ExecuteAsync(run, ct) is { } problem) throw new SyncFailedException(problem);
    }
}

/// <summary>In a queue of its own: it takes long and must not hold up the others, nor wait for them.</summary>
public sealed class PriceSyncJob(SyncPrices sync)
{
    public const string Id = "sync-prices";
    public const string QueueName = "prices";

    [Queue(QueueName)]
    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken ct)
    {
        if (await sync.ExecuteAsync(ct) is { } problem) throw new SyncFailedException(problem);
    }
}

public sealed class WeekReminderJob(SendWeekReminders send, ILogger<WeekReminderJob> logger)
{
    public const string Id = "send-week-reminders";

    // no retry: who already got the message would get it again
    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken ct)
    {
        var result = await send.ExecuteAsync(ct);
        logger.LogInformation("Reminders: {Sent} sent, {Removed} devices removed, {Failed} failed",
            result.Sent, result.Removed, result.Failed);
        if (result.Failed > 0) throw new SyncFailedException($"{result.Failed} reminders could not be sent.");
    }
}

/// <summary>Carries what went wrong into the failed job.</summary>
public sealed class SyncFailedException(string message) : Exception(message);

/// <summary>Enqueues work for the sync process. The API process never runs jobs itself.</summary>
internal sealed class HangfireSyncQueue(IBackgroundJobClient jobs) : ISyncQueue
{
    public void RequestWeekMenuSync() => jobs.Enqueue<WeekMenuSyncJob>(j => j.RunAsync(CancellationToken.None));

    public void RequestArchiveSync(Guid run) =>
        jobs.Enqueue<ArchiveSyncJob>(j => j.RunAsync(run, CancellationToken.None));
}
