using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Adapters.Mongo.Jobs;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Mongo;

public static class DependencyInjection
{
    public static IServiceCollection AddMongo(this IServiceCollection services, MongoOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton<MongoContext>();
        services.AddScoped<IRecipeRepository, RecipeRepository>();
        services.AddScoped<IWeekMenuRepository, WeekMenuRepository>();
        services.AddScoped<ISyncRunRepository, SyncRunRepository>();
        services.AddScoped<IHouseholdRepository, HouseholdRepository>();
        services.AddScoped<IWeekPlanRepository, WeekPlanRepository>();
        services.AddScoped<IShoppingTickRepository, ShoppingTickRepository>();
        services.AddScoped<IRecipeRecordRepository, RecipeRecordRepository>();
        services.AddScoped<IPantryRepository, PantryRepository>();
        services.AddScoped<IArchiveRepository, ArchiveRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();
        services.AddScoped<ITrialRepository, TrialRepository>();
        services.AddScoped<IPriceRepository, PriceRepository>();
        return services;
    }

    /// <summary>The job storage shared by the API, which enqueues, and the sync process, which runs the jobs.</summary>
    public static IServiceCollection AddMongoSyncQueue(this IServiceCollection services, MongoOptions options)
    {
        services.AddSingleton<JobStorage>(_ => MongoJobStorage.Create(options));
        services.AddSingleton<IBackgroundJobClient>(sp => new BackgroundJobClient(sp.GetRequiredService<JobStorage>()));
        services.AddSingleton<ISyncQueue, HangfireSyncQueue>();
        return services;
    }

    public static Task EnsureMongoIndexesAsync(this IServiceProvider services) =>
        services.GetRequiredService<MongoContext>().EnsureIndexesAsync();
}
