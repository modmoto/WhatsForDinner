using System.Security.Claims;
using WhatsForDinner.Adapters.WebPush;
using WhatsForDinner.Application.Notifications;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Adapters.Rest;

internal static class PushEndpoints
{
    public static void MapPush(this RouteGroupBuilder push)
    {
        push.MapGet("/", (WebPushOptions options) =>
            new PushKeyDto(options.HasPublicKey ? options.PublicKey : null));

        push.MapPut("/subscription", async (PushSubscriptionDto body, ClaimsPrincipal user,
            SubscribeToReminders subscribe, CancellationToken ct) =>
        {
            await subscribe.ExecuteAsync(user.UserId(), body.Endpoint, body.P256dh, body.Auth, ct);
            return Results.NoContent();
        });

        // the address in the body: addresses end up in logs
        push.MapPost("/subscription/remove", async (PushEndpointDto body, ClaimsPrincipal user,
            UnsubscribeFromReminders unsubscribe, CancellationToken ct) =>
        {
            await unsubscribe.ExecuteAsync(user.UserId(), body.Endpoint, ct);
            return Results.NoContent();
        });
    }
}
