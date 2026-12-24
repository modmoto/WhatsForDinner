using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using WhatsForDinner.Adapters.WebPush;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Notifications;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public sealed class PushSenderTests
{
    [Theory]
    [InlineData(HttpStatusCode.Created, PushResult.Sent)]
    [InlineData(HttpStatusCode.Gone, PushResult.Gone)]
    [InlineData(HttpStatusCode.Forbidden, PushResult.Failed)]
    public async Task Sends_a_signed_and_encrypted_message(HttpStatusCode answer, PushResult expected)
    {
        var (publicKey, privateKey) = NewKeys();
        var service = new PushService(answer);
        var sender = new PushSender(new HttpClient(service),
            new WebPushOptions { PublicKey = publicKey, PrivateKey = privateKey }, NullLogger<PushSender>.Instance);
        var device = new PushSubscription("anna", "https://web.push.apple.com/abc", NewKeys().Public,
            Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)));

        var result = await sender.SendAsync(device, new Reminder(ReminderKind.NewWeek, new IsoWeek(2026, 53)),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, result);
        Assert.Equal(device.Endpoint, service.Request!.RequestUri!.ToString());
        Assert.NotNull(service.Request.Headers.Authorization);
        Assert.Equal("aes128gcm", Assert.Single(service.Request.Content!.Headers.ContentEncoding));
    }

    [Fact]
    public void Text_of_an_unset_variable_is_no_key() =>
        Assert.False(new WebPushOptions { PublicKey = "$(WEBPUSH_PUBLIC_KEY)" }.HasPublicKey);

    private static (string Public, string Private) NewKeys()
    {
        using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(true);
        return (Base64Url.EncodeToString([4, .. p.Q.X!, .. p.Q.Y!]), Base64Url.EncodeToString(p.D));
    }

    private sealed class PushService(HttpStatusCode answer) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(answer));
        }
    }
}
