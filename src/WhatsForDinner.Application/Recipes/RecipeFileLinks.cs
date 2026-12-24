using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

public sealed record FileTicket(long Expires, string Signature);

/// <summary>
/// Lets a browser load one file without an access token, for 1 to 2 hours. Sign only for a user who may see the
/// recipe. The key lives as long as the process, so a restart voids all tickets and there is no secret to manage.
/// </summary>
public sealed class RecipeFileLinks(IClock clock)
{
    private static readonly long Window = (long)TimeSpan.FromHours(1).TotalSeconds;

    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    public FileTicket Sign(Guid recipeId, string name)
    {
        // full hours: the same link within an hour, so the browser can cache the file
        var expires = (clock.Now.ToUnixTimeSeconds() / Window + 2) * Window;
        return new FileTicket(expires, Signature(recipeId, name, expires));
    }

    public bool IsValid(Guid recipeId, string name, long expires, string signature) =>
        expires > clock.Now.ToUnixTimeSeconds()
        && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(signature), Encoding.UTF8.GetBytes(Signature(recipeId, name, expires)));

    private string Signature(Guid recipeId, string name, long expires) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{recipeId:N}/{expires}/{name}")));
}
