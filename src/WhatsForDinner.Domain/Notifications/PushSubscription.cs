using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Notifications;

/// <summary>A device of a user that wants reminders: the address at its push service and its keys.</summary>
public sealed record PushSubscription(string UserId, string Endpoint, string P256dh, string Auth)
{
    private const int MaxLength = 2000;

    // the server posts to this address, so only the push services of the browsers are taken
    private static readonly string[] PushServices =
        ["web.push.apple.com", "fcm.googleapis.com", "push.services.mozilla.com", "notify.windows.com"];

    public static PushSubscription Create(string userId, string endpoint, string p256dh, string auth)
    {
        if (!IsPushService(endpoint) || !IsKey(p256dh) || !IsKey(auth))
            throw new DomainException(DomainError.PushSubscriptionInvalid);
        return new(userId, endpoint, p256dh, auth);
    }

    private static bool IsPushService(string endpoint) =>
        endpoint.Length <= MaxLength && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && PushServices.Any(s => uri.Host == s || uri.Host.EndsWith('.' + s));

    private static bool IsKey(string key) =>
        key.Length is > 0 and <= 200 && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '=');
}
