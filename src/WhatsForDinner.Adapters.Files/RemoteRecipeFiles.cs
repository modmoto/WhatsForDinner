using System.Globalization;
using System.Net;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Files;

public sealed class UploadOptions
{
    public const string Route = "/api/upload";
    public const string KeyHeader = "X-Upload-Key";

    /// <summary>The app that holds the files, for a sync on another machine. Empty: the files are on this one.</summary>
    public string Url { get; set; } = "";

    /// <summary>Secret of app and sync. The app takes no uploads without one.</summary>
    public string Key { get; set; } = "";

    /// <summary>Refuses short keys and a pipeline variable that was never set ("$(NAME)").</summary>
    public bool HasKey => Key.Length >= 32 && !Key.StartsWith("$(", StringComparison.Ordinal);
}

/// <summary>The files of another machine's app, reached through its upload API.</summary>
public sealed class RemoteRecipeFiles : IRecipeFiles
{
    private readonly HttpClient _http;

    public RemoteRecipeFiles(HttpClient http, UploadOptions options)
    {
        var url = new Uri(options.Url.TrimEnd('/') + UploadOptions.Route + "/");
        if (url.Scheme != Uri.UriSchemeHttps && !url.IsLoopback)
            throw new InvalidOperationException("Upload:Url must use https.");
        if (!options.HasKey) throw new InvalidOperationException("Upload:Key is missing or too short.");

        _http = http;
        _http.BaseAddress = url;
        _http.DefaultRequestHeaders.Add(UploadOptions.KeyHeader, options.Key);
    }

    public async Task SaveAsync(Guid recipeId, string name, Stream content, CancellationToken ct = default)
    {
        using var response = await _http.PutAsync(PathOf(recipeId, name), new StreamContent(content), ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<bool> ExistsAsync(Guid recipeId, string name, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, PathOf(recipeId, name));
        using var response = await _http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<Stream?> OpenReadAsync(Guid recipeId, string name, CancellationToken ct = default)
    {
        var response = await _http.GetAsync(PathOf(recipeId, name), HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(ct);
    }

    public async Task DeleteAsync(Guid recipeId, string name, CancellationToken ct = default)
    {
        using var response = await _http.DeleteAsync(PathOf(recipeId, name), ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteAllAsync(Guid recipeId, CancellationToken ct = default)
    {
        using var response = await _http.DeleteAsync($"recipes/{recipeId}", ct);
        response.EnsureSuccessStatusCode();
    }

    public long FreeBytes()
    {
        using var response = _http.Send(new HttpRequestMessage(HttpMethod.Get, "free"));
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(response.Content.ReadAsStream());
        return long.Parse(reader.ReadToEnd(), CultureInfo.InvariantCulture);
    }

    private static string PathOf(Guid recipeId, string name) => $"recipes/{recipeId}/{Uri.EscapeDataString(name)}";
}
