using Hangfire;
using Hangfire.Dashboard;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Adapters.Rewe;
using WhatsForDinner.Application;

var builder = WebApplication.CreateBuilder(args);

var mongo = builder.Configuration.GetSection("Mongo").Get<MongoOptions>() ?? new MongoOptions();
builder.Services
    .AddApplication()
    .AddStrictJson()
    .AddIngredients()
    .AddRewe()
    .AddMongo(mongo)
    .AddRecipeFiles(builder.Configuration.GetSection("Files").Get<FilesOptions>() ?? new FilesOptions())
    .AddMongoSyncQueue(mongo);
// dashboard only – jobs run in the sync process (no AddHangfireServer here)
builder.Services.AddHangfire((sp, c) => c.UseStorage(sp.GetRequiredService<JobStorage>()));
builder.Services.AddAppAuth(builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions(),
    builder.Environment.IsDevelopment());

var app = builder.Build();

await app.Services.EnsureMongoIndexesAsync();

app.UseDomainErrors();
app.UseAuthentication();
app.UseAuthorization();
// serves the Blazor WASM assets and index.html for all page routes (StaticWebAssetSpaFallbackEnabled
// in WhatsForDinner.Web) – no MapFallbackToFile on top: two fallbacks are ambiguous (500)
app.MapStaticAssets();
app.MapApi();
app.MapRecipeFiles();
app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [new CheckedByEndpoint()] })
    .RequireAuthorization(Auth.Dashboard);

app.Run();

/// <summary>Hangfire would only let local requests in; the endpoint policy decides instead.</summary>
internal sealed class CheckedByEndpoint : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => true;
}
