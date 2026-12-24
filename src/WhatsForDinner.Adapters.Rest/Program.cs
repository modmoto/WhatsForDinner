using Hangfire;
using Hangfire.Dashboard;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Mongo;
using WhatsForDinner.Adapters.Rest;

var builder = WebApplication.CreateBuilder(args);

builder.AddApiServices();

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
app.MapBooklets();
app.MapUpload(app.Configuration.GetSection("Upload").Get<UploadOptions>() ?? new UploadOptions());
app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [new CheckedByEndpoint()] })
    .RequireAuthorization(Auth.Dashboard);

app.Run();

/// <summary>Hangfire would only let local requests in; the endpoint policy decides instead.</summary>
internal sealed class CheckedByEndpoint : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => true;
}
