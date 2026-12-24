using Hangfire;
using Hangfire.Console;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.HelloFresh;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Mongo.Jobs;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Sync;

public static class SyncServices
{
    public static void AddSyncServices(this WebApplicationBuilder builder)
    {
        var mongo = builder.Configuration.GetSection("Mongo").Get<MongoOptions>() ?? new MongoOptions();
        builder.Services
            .AddApplication(builder.Configuration.GetSection("Archive").Get<ArchiveOptions>())
            .AddSync()
            .AddHelloFresh()
            .AddIngredients()
            .AddMongo(mongo)
            .AddMongoSyncQueue(mongo);

        var upload = builder.Configuration.GetSection("Upload").Get<UploadOptions>() ?? new UploadOptions();
        if (upload.Url.Length > 0) builder.Services.AddRemoteRecipeFiles(upload);
        else builder.Services.AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions());

        var console = new JobConsole();
        builder.Logging.AddProvider(console);
        builder.Services.AddSingleton<IJobProgress>(console);
        builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>())
            .UseConsole()
            .UseFilter(console));
        // one worker: requests to external systems stay sequential
        if (builder.Configuration.RunsJobs()) builder.Services.AddHangfireServer(o => o.WorkerCount = 1);
    }

    /// <summary>False where another machine runs the jobs of the same database, as on the server.</summary>
    public static bool RunsJobs(this IConfiguration configuration) => configuration.GetValue("Sync:Enabled", true);
}
