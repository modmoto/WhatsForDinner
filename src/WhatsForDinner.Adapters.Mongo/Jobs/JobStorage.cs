using Hangfire;
using Hangfire.Mongo;
using Hangfire.Mongo.Migration.Strategies;
using Hangfire.Mongo.Migration.Strategies.Backup;
using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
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

/// <summary>Never retried by Hangfire: a run records its outcome itself, and the next one picks up where it ended.</summary>
public sealed class WeekMenuSyncJob(SyncWeekMenus sync)
{
    public const string Id = "sync-week-menus";

    [AutomaticRetry(Attempts = 0)]
    public Task RunAsync(CancellationToken ct) => sync.ExecuteAsync(ct);
}

/// <summary>One part of the archive sync; it enqueues the next one itself, so other jobs get their turn between.</summary>
public sealed class ArchiveSyncJob(SyncArchive sync)
{
    [AutomaticRetry(Attempts = 0)]
    public Task RunAsync(Guid run, CancellationToken ct) => sync.ExecuteAsync(run, ct);
}

/// <summary>Enqueues work for the sync process. The API process never runs jobs itself.</summary>
internal sealed class HangfireSyncQueue(IBackgroundJobClient jobs) : ISyncQueue
{
    public void RequestWeekMenuSync() => jobs.Enqueue<WeekMenuSyncJob>(j => j.RunAsync(CancellationToken.None));

    public void RequestArchiveSync(Guid run) =>
        jobs.Enqueue<ArchiveSyncJob>(j => j.RunAsync(run, CancellationToken.None));
}
