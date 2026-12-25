using System.Security.Cryptography;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

/// <summary>Lives as long as the process; for hosts without stored files.</summary>
public sealed class RandomLinkKey : ILinkKey
{
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    public byte[] Read() => _key;
}
