using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

public sealed record FileTicket(long Expires, string Signature);

/// <summary>
/// Lets a browser load one file without an access token: a picture for 1 to 2 weeks, so it stays in the browser's
/// cache, anything else for 1 to 2 hours. Sign only for a user who may see the recipe.
/// </summary>
public sealed class RecipeFileLinks(IClock clock, ILinkKey key)
{
    private static readonly long Hour = (long)TimeSpan.FromHours(1).TotalSeconds;
    private static readonly long Week = (long)TimeSpan.FromDays(7).TotalSeconds;

    private readonly byte[] _key = key.Read();

    public FileTicket Sign(Guid recipeId, string name)
    {
        // full windows: the same link within one, so the browser can cache the file
        var window = IsPicture(name) ? Week : Hour;
        var expires = (clock.Now.ToUnixTimeSeconds() / window + 2) * window;
        return new FileTicket(expires, Signature(recipeId, name, expires));
    }

    public bool IsValid(Guid recipeId, string name, long expires, string signature) =>
        expires > clock.Now.ToUnixTimeSeconds()
        && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(signature), Encoding.UTF8.GetBytes(Signature(recipeId, name, expires)));

    public static bool IsPicture(string name) =>
        Path.GetExtension(name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp";

    private string Signature(Guid recipeId, string name, long expires) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{recipeId:N}/{expires}/{name}")));
}
