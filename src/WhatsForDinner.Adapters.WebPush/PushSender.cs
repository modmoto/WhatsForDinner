using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Notifications;
using PushSubscription = WhatsForDinner.Domain.Notifications.PushSubscription;

namespace WhatsForDinner.Adapters.WebPush;

internal sealed class PushSender(HttpClient http, WebPushOptions options, ILogger<PushSender> logger) : IPushSender
{
    // a reminder older than that is replaced by the one of the next day
    private const int SecondsToLive = 12 * 60 * 60;

    public async Task<PushResult> SendAsync(
        PushSubscription subscription, Reminder reminder, CancellationToken ct = default)
    {
        var target = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = subscription.Endpoint };
        target.SetKey(PushEncryptionKeyName.P256DH, subscription.P256dh);
        target.SetKey(PushEncryptionKeyName.Auth, subscription.Auth);
        // codes only: the texts are the app's
        var message = new PushMessage(JsonSerializer.Serialize(
            new { kind = reminder.Kind.ToString(), week = reminder.Week.Week }))
        {
            TimeToLive = SecondsToLive,
        };
        var client = new PushServiceClient(http)
        {
            DefaultAuthentication = new VapidAuthentication(options.PublicKey, options.PrivateKey)
            {
                Subject = options.Subject,
            },
        };

        try
        {
            await client.RequestPushMessageDeliveryAsync(target, message, ct);
            return PushResult.Sent;
        }
        catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushResult.Gone;
        }
        catch (Exception e) when (e is PushServiceClientException or HttpRequestException
                                      or ArgumentException or FormatException)
        {
            // never the endpoint: whoever knows it can address the device
            logger.LogWarning("A reminder was not sent: {Reason}",
                e is PushServiceClientException refused ? $"status {(int)refused.StatusCode}" : e.GetType().Name);
            return PushResult.Failed;
        }
    }
}
