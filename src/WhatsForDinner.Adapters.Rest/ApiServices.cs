using Hangfire;
using Hangfire.Console;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Pdf;
using WhatsForDinner.Adapters.Rewe;
using WhatsForDinner.Adapters.WebPush;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Rest;

public static class ApiServices
{
    public static void AddApiServices(this WebApplicationBuilder builder)
    {
        var mongo = builder.Configuration.GetSection("Mongo").Get<MongoOptions>() ?? new MongoOptions();
        // the API only tells the app the public key, the sync process sends
        builder.Services.AddSingleton(
            builder.Configuration.GetSection("WebPush").Get<WebPushOptions>() ?? new WebPushOptions());
        builder.Services.AddSingleton(
            builder.Configuration.GetSection("Operator").Get<OperatorOptions>() ?? new OperatorOptions());
        builder.Services
            .AddApplication(builder.Configuration.GetSection("Archive").Get<ArchiveOptions>())
            .AddBasket()
            .AddBooklet()
            .AddStrictJson()
            .AddIngredients()
            .AddRewe()
            .AddBookletPrinter()
            .AddMongo(mongo)
            .AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions())
            .AddMongoSyncQueue(mongo);
        // dashboard only – jobs run in the sync process (no AddHangfireServer here)
        builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>())
            .UseConsole()); // shows what the jobs logged
        builder.Services.AddAppAuth(builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions(),
            builder.Environment.IsDevelopment());
    }
}
