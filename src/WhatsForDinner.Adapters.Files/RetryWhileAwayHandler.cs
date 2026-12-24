using System.Net;

namespace WhatsForDinner.Adapters.Files;

/// <summary>Waits while the app is away, such as during a deployment, instead of failing the sync.</summary>
public sealed class RetryWhileAwayHandler(TimeSpan pause, int attempts) : DelegatingHandler
{
    public static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(5);

    public RetryWhileAwayHandler() : this(TimeSpan.FromSeconds(5), 36) => InnerHandler = new SocketsHttpHandler();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // a stream can only be sent again from a buffer
        if (request.Content is { } content) await content.LoadIntoBufferAsync(ct);
        for (var attempt = 1;; attempt++)
        {
            try
            {
                var response = await base.SendAsync(request, ct);
                if (attempt >= attempts || !IsAway(response.StatusCode)) return response;
                response.Dispose();
            }
            catch (HttpRequestException) when (attempt < attempts)
            {
            }

            await Task.Delay(pause, ct);
        }
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken ct) =>
        SendAsync(request, ct).GetAwaiter().GetResult();

    private static bool IsAway(HttpStatusCode status) =>
        status is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
}
