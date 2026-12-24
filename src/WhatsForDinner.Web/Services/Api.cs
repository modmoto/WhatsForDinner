using System.Net;
using System.Net.Http.Json;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

public sealed class Api(HttpClient http)
{
    public async Task<IReadOnlyList<GreetingDto>> GreetingsAsync() =>
        await http.GetFromJsonAsync<List<GreetingDto>>("api/greetings") ?? [];

    /// <summary>Null when saved, otherwise the reason the server gave.</summary>
    public async Task<string?> SayHelloAsync(string name)
    {
        var response = await http.PostAsJsonAsync("api/greetings", new SayHelloDto(name));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return ErrorTexts.For((await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code);
        response.EnsureSuccessStatusCode();
        return null;
    }

    public Task<MeDto?> MeAsync() => http.GetFromJsonAsync<MeDto>("api/me");

    public async Task RequestSyncAsync() => (await http.PostAsync("api/admin/sync", null)).EnsureSuccessStatusCode();

    public async Task OpenDashboardSessionAsync() =>
        (await http.PostAsync("api/admin/dashboard-session", null)).EnsureSuccessStatusCode();

    public async Task CloseDashboardSessionAsync() =>
        (await http.DeleteAsync("api/dashboard-session")).EnsureSuccessStatusCode();
}
