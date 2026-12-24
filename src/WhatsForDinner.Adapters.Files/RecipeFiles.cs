using System.Buffers;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Files;

public sealed class FilesOptions
{
    /// <summary>Folder of all files; API and sync process need the same one. Empty: in the user's local data.</summary>
    public string Path { get; set; } = "";
}

internal sealed class RecipeFiles(FilesOptions options) : IRecipeFiles
{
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
        if (PathOf(recipeId, name) is { } path && File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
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
