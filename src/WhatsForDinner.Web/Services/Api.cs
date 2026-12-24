using System.Net.Http.Json;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

public sealed class Api(HttpClient http)
{
    public Task<SyncStatusDto?> SyncStatusAsync() => http.GetFromJsonAsync<SyncStatusDto>("api/admin/sync");

    public async Task RequestSyncAsync() => (await http.PostAsync("api/admin/sync", null)).EnsureSuccessStatusCode();

    public Task<UnknownIngredientsDto?> UnknownIngredientsAsync() =>
        http.GetFromJsonAsync<UnknownIngredientsDto>("api/admin/unknown-ingredients");

    public async Task OpenDashboardSessionAsync() =>
        (await http.PostAsync("api/admin/dashboard-session", null)).EnsureSuccessStatusCode();

    public async Task CloseDashboardSessionAsync() =>
        (await http.DeleteAsync("api/dashboard-session")).EnsureSuccessStatusCode();
}
