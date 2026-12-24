using System.Net;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.HelloFresh;

/// <summary>
/// Reads the public pages of hellofresh.de, one request per interval over all calls. A refusal (403, 429) is
/// reported as such and is not worked around.
/// </summary>
public sealed class HelloFreshRecipeSource : IRecipeSource
{
    private const string Site = "https://www.hellofresh.de";
    private const int MostRedirects = 3;

    private readonly HttpClient _http;
    private readonly TimeSpan _interval;
    private readonly SemaphoreSlim _turn = new(1, 1);
    private long? _lastRequest;

    public HelloFreshRecipeSource()
        : this(
            new SocketsHttpHandler
            {
                // redirects are followed here, so they are slowed down too
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            },
            TimeSpan.FromSeconds(1))
    {
    }

    public HelloFreshRecipeSource(HttpMessageHandler handler, TimeSpan interval)
    {
        _http = new HttpClient(handler);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WhatsForDinner/1.0");
        _interval = interval;
    }

    public int ParserVersion => 1;

    public async Task<IReadOnlyList<MenuDish>> FetchMenuAsync(int year, int week, CancellationToken ct = default)
    {
        var isoWeek = $"{year}-W{week:00}";
        using var response = await GetAsync(new Uri($"{Site}/menus/{isoWeek}"), ct);
        if (response is null) return [];
        return MenuPage.Parse(await response.Content.ReadAsStringAsync(ct), isoWeek);
    }

    public async Task<IReadOnlyList<ArchiveRecipe>> FetchArchiveAsync(CancellationToken ct = default)
    {
        using var response = await GetAsync(new Uri($"{Site}/sitemap_recipe_pages.xml"), ct)
            ?? throw new InvalidDataException("HelloFresh has no sitemap of recipes.");
        return Sitemap.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    public async Task<SourceRecipe?> FetchRecipeAsync(Uri page, CancellationToken ct = default)
    {
        using var response = await GetAsync(page, ct);
        return response is null ? null : RecipePage.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    public async Task<Stream?> OpenFileAsync(Uri url, CancellationToken ct = default)
    {
        var response = await GetAsync(url, ct);
        // disposing the stream releases the response
        return response is null ? null : await response.Content.ReadAsStreamAsync(ct);
    }

    /// <summary>Addresses come from scraped data, so only HelloFresh is ever asked.</summary>
    internal static bool IsHelloFresh(Uri url) =>
        url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps
        && (url.Host is "www.hellofresh.de" or "img.hellofresh.com");

    private async Task<HttpResponseMessage?> GetAsync(Uri url, CancellationToken ct)
    {
        for (var redirects = 0; redirects <= MostRedirects; redirects++)
        {
            if (!IsHelloFresh(url)) throw new InvalidDataException($"Not a HelloFresh address: {url}");

            await WaitForTurnAsync(ct);
            var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.IsSuccessStatusCode) return response;

            using (response)
            {
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return null;
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    throw new SourceRefusedException($"HelloFresh answered {(int)response.StatusCode} for {url}");
                if ((int)response.StatusCode is < 300 or >= 400 || response.Headers.Location is not { } location)
                    throw new HttpRequestException(
                        $"HelloFresh answered {(int)response.StatusCode} for {url}", null, response.StatusCode);
                url = new Uri(url, location);
            }
        }

        throw new HttpRequestException($"Too many redirects at {url}");
    }

    private async Task WaitForTurnAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (_lastRequest is { } last)
            {
                var wait = _interval - TimeProvider.System.GetElapsedTime(last);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            }

            _lastRequest = TimeProvider.System.GetTimestamp();
        }
        finally
        {
            _turn.Release();
        }
    }
}
