using System.Net.Http.Headers;

namespace WhatsForDinner.Web.Services.Auth;

/// <summary>Adds the access token to API calls of a signed-in user; anonymous calls go out untouched and at once.</summary>
public sealed class BearerWhenSignedIn(IServiceProvider services) : DelegatingHandler
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(6);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var session = services.GetRequiredService<Session>();
        if (await session.WasSignedInAsync())
        {
            var (state, token) = await session.TokenAsync(Patience);
            if (state == TokenState.Available)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            // without the token a signed-in call would be refused: better "no network" than "no access"
            else if (state == TokenState.Unreachable && NeedsSignIn(request.RequestUri))
                throw new HttpRequestException("The sign-in service cannot be reached.");
        }
        return await base.SendAsync(request, ct);
    }

    private static bool NeedsSignIn(Uri? uri) =>
        uri is not null && (uri.AbsolutePath.Contains("/api/admin/") || uri.AbsolutePath.Contains("/api/household")
            || uri.AbsolutePath.Contains("/api/invitations")
            || uri.AbsolutePath.Contains("/api/recipes") || uri.AbsolutePath.Contains("/api/ingredients")
            || uri.AbsolutePath.Contains("/api/weeks") || uri.AbsolutePath.Contains("/api/pantry")
            || uri.AbsolutePath.Contains("/api/push")
            || uri.AbsolutePath.Contains("/api/access"));
}
