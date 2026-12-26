using System.Buffers;
using System.Security.Cryptography;
using SkiaSharp;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Files;

public sealed class FilesOptions
{
    /// <summary>Folder of all files; API and sync process need the same one. Empty: in the user's local data.</summary>
    public string Path { get; set; } = "";
}

internal sealed class RecipeFiles(FilesOptions options) : IRecipeFiles, IRecipePictures, ILinkKey
{
    private const int Quality = 85;
    private const int PreviewWidth = 24;
    private const int PreviewQuality = 50;

    // decoded pictures are large, a list asks for many at once
    private readonly SemaphoreSlim _scaling = new(2);

    private static readonly SearchValues<char> Allowed =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_.");

    private readonly string _root = Path.GetFullPath(Path.Combine(
        options.Path.Length > 0
            ? options.Path
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "WhatsForDinner", "files"),
        "recipes"));

    public async Task SaveAsync(Guid recipeId, string name, Stream content, CancellationToken ct = default)
    {
        var path = PathOf(recipeId, name)
            ?? throw new ArgumentException($"Not a file name: '{name}'", nameof(name));
        await SaveAsync(path, content, ct);
    }

    private static async Task SaveAsync(string path, Stream content, CancellationToken ct)
    {
        var folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);

        // starts with a dot, so it is never served
        var unfinished = Path.Combine(folder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var file = File.Create(unfinished))
                await content.CopyToAsync(file, ct);
            File.Move(unfinished, path, overwrite: true);
        }
        finally
        {
            File.Delete(unfinished);
        }
    }

    public Task<bool> ExistsAsync(Guid recipeId, string name, CancellationToken ct = default) =>
        Task.FromResult(PathOf(recipeId, name) is { } path && File.Exists(path));

    public Task<Stream?> OpenReadAsync(Guid recipeId, string name, CancellationToken ct = default) =>
        Task.FromResult<Stream?>(PathOf(recipeId, name) is { } path && File.Exists(path) ? File.OpenRead(path) : null);

    public Task DeleteAsync(Guid recipeId, string name, CancellationToken ct = default)
    {
        if (PathOf(recipeId, name) is { } path && File.Exists(path))
        {
            File.Delete(path);
            foreach (var scaled in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, $".w*.{name}.webp"))
                File.Delete(scaled);
        }
        return Task.CompletedTask;
    }

    public async Task<PictureFile?> OpenScaledAsync(
        Guid recipeId, string name, int width, CancellationToken ct = default)
    {
        if (PathOf(recipeId, name) is not { } path || !File.Exists(path)) return null;
        var scaled = ScaledPathOf(path, width);
        if (!IsCurrent(scaled, path))
        {
            await _scaling.WaitAsync(ct);
            try
            {
                if (!IsCurrent(scaled, path) && Scale(path, width, Quality) is { } smaller)
                {
                    using (smaller)
                        await SaveAsync(scaled, smaller.AsStream(), ct);
                }
            }
            finally
            {
                _scaling.Release();
            }
        }

        return IsCurrent(scaled, path)
            ? new PictureFile(File.OpenRead(scaled), true)
            : new PictureFile(File.OpenRead(path), false);
    }

    public byte[]? Preview(Guid recipeId, string name)
    {
        if (PathOf(recipeId, name) is not { } path || !File.Exists(path)) return null;
        var preview = ScaledPathOf(path, PreviewWidth);
        if (IsCurrent(preview, path)) return File.ReadAllBytes(preview);

        using var smaller = Scale(path, PreviewWidth, PreviewQuality);
        if (smaller is null) return null;
        var bytes = smaller.ToArray();
        var unfinished = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        File.WriteAllBytes(unfinished, bytes);
        File.Move(unfinished, preview, overwrite: true);
        return bytes;
    }

    // starts with a dot: not reachable by its own name
    private static string ScaledPathOf(string path, int width) =>
        Path.Combine(Path.GetDirectoryName(path)!, $".w{width}.{Path.GetFileName(path)}.webp");

    public byte[] Read()
    {
        var path = Path.Combine(Path.GetDirectoryName(_root)!, "links.key");
        if (File.Exists(path) && File.ReadAllBytes(path) is { Length: 32 } stored) return stored;

        var key = RandomNumberGenerator.GetBytes(32);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var file = new FileStream(path, options))
            file.Write(key);
        return key;
    }

    private static bool IsCurrent(string scaled, string original) =>
        File.Exists(scaled) && File.GetLastWriteTimeUtc(scaled) >= File.GetLastWriteTimeUtc(original);

    /// <summary>Null: keep the original, because it is not wider, is turned by its metadata or cannot be read.</summary>
    private static SKData? Scale(string path, int width, int quality)
    {
        using var codec = SKCodec.Create(path);
        if (codec is null || codec.EncodedOrigin != SKEncodedOrigin.TopLeft || codec.Info.Width <= width) return null;
        // a preview needs no full decode, jpg can be read at an eighth of its size
        var decoded = width == PreviewWidth ? codec.GetScaledDimensions((float)width / codec.Info.Width) : codec.Info.Size;
        using var original = SKBitmap.Decode(codec, codec.Info.WithSize(decoded.Width, decoded.Height));
        if (original is null) return null;
        var size = new SKImageInfo(width, (int)Math.Round(original.Height * (double)width / original.Width));
        using var smaller = original.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return smaller?.Encode(SKEncodedImageFormat.Webp, quality);
    }

    public Task DeleteAllAsync(Guid recipeId, CancellationToken ct = default)
    {
        var folder = Path.Combine(_root, recipeId.ToString());
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        return Task.CompletedTask;
    }

    public long FreeBytes()
    {
        Directory.CreateDirectory(_root);
        // on Unix any folder names its own disk, on Windows only the drive letter counts
        return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(_root)! : _root).AvailableFreeSpace;
    }

    /// <summary>Null: the name could leave the recipe's folder or is otherwise not allowed.</summary>
    private string? PathOf(Guid recipeId, string name) =>
        name.Length is > 0 and <= 200 && name[0] != '.' && !name.AsSpan().ContainsAnyExcept(Allowed)
            ? Path.Combine(_root, recipeId.ToString(), name)
            : null;
}
