using System.Buffers.Text;

namespace WhatsForDinner.Adapters.WebPush;

/// <summary>The VAPID key pair that signs our messages. Without it there are no reminders.</summary>
public sealed class WebPushOptions
{
    public string PublicKey { get; set; } = "";
    public string PrivateKey { get; set; } = "";

    /// <summary>Tells the push service who sends: an https or mailto address.</summary>
    public string Subject { get; set; } = "https://whatsfordinner.modmoto.dev";

    public bool HasPublicKey => IsKey(PublicKey, 65);
    public bool IsConfigured => HasPublicKey && IsKey(PrivateKey, 32);

    // an unset variable of the pipeline arrives as text, not as empty
    private static bool IsKey(string key, int bytes) =>
        Base64Url.IsValid(key, out var length) && length == bytes;
}
