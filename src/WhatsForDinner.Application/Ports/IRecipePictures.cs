namespace WhatsForDinner.Application.Ports;

public sealed record PictureFile(Stream Content, bool IsScaled);

public interface IRecipePictures
{
    /// <summary>
    /// The picture narrowed to the width as WebP, or the original if it is not wider. Null: there is no such file.
    /// </summary>
    Task<PictureFile?> OpenScaledAsync(Guid recipeId, string name, int width, CancellationToken ct = default);
}
