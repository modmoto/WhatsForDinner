using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>A photo a household uploads for a recipe of its own.</summary>
public static class Photo
{
    public const int MaxBytes = 8 * 1024 * 1024;

    /// <summary>By the content, not by what the sender calls it: only JPEG, PNG and WebP.</summary>
    public static string ExtensionOf(ReadOnlySpan<byte> content)
    {
        if (content.Length > MaxBytes) throw new DomainException(DomainError.PhotoTooLarge);
        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "jpg";
        if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "png";
        if (content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8)) return "webp";
        throw new DomainException(DomainError.PhotoTypeNotAllowed);
    }
}
