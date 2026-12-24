using Hangfire;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.HelloFresh;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Mongo.Jobs;
using WhatsForDinner.Application;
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
            .AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions())
            .AddMongoSyncQueue(mongo);

        builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>()));
        // one worker: requests to external systems stay sequential
        builder.Services.AddHangfireServer(o => o.WorkerCount = 1);
    }
}
