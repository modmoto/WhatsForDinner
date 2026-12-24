using System.Net;
using System.Net.Http.Json;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

public sealed class Api(HttpClient http)
{
    /// <summary>Shown at once when going back to the list, so the browser finds its scroll position again.</summary>
    public WeekRecipesDto? LastWeekRecipes { get; private set; }

    public async Task<WeekRecipesDto?> WeekRecipesAsync() =>
        LastWeekRecipes = await http.GetFromJsonAsync<WeekRecipesDto>("api/recipes/menu");

    /// <summary>Null: there is no such recipe.</summary>
    public async Task<RecipeDto?> RecipeAsync(Guid id)
    {
        using var response = await http.GetAsync($"api/recipes/{id}");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>();
    }

    public Task<SyncStatusDto?> SyncStatusAsync() => http.GetFromJsonAsync<SyncStatusDto>("api/admin/sync");

    public async Task RequestSyncAsync() => (await http.PostAsync("api/admin/sync", null)).EnsureSuccessStatusCode();

    public Task<UnknownIngredientsDto?> UnknownIngredientsAsync() =>
        http.GetFromJsonAsync<UnknownIngredientsDto>("api/admin/unknown-ingredients");

    public async Task OpenDashboardSessionAsync() =>
        (await http.PostAsync("api/admin/dashboard-session", null)).EnsureSuccessStatusCode();

    public async Task CloseDashboardSessionAsync() =>
        (await http.DeleteAsync("api/dashboard-session")).EnsureSuccessStatusCode();
}
