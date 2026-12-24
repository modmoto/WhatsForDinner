using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Tests;

public sealed class RecipeFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wfd-files-").FullName;
    private readonly Guid _recipe = Guid.NewGuid();
    private readonly IRecipeFiles _files;

    public RecipeFilesTests() => _files = new ServiceCollection()
        .AddRecipeFiles(new FilesOptions { Path = Path.Combine(_folder, "volume") })
        .BuildServiceProvider().GetRequiredService<IRecipeFiles>();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_saved_file_lies_in_the_folder_of_its_recipe()
    {
        await _files.SaveAsync(_recipe, "card.pdf", new MemoryStream([1, 2]), Ct);
        await _files.SaveAsync(_recipe, "card.pdf", new MemoryStream([3]), Ct);

        var folder = Path.Combine(_folder, "volume", "recipes", _recipe.ToString());
        Assert.Equal([Path.Combine(folder, "card.pdf")], Directory.GetFiles(folder));
        Assert.True(await _files.ExistsAsync(_recipe, "card.pdf", Ct));
        await using var stored = await _files.OpenReadAsync(_recipe, "card.pdf", Ct);
        Assert.Equal(3, stored!.ReadByte());
        Assert.Equal(-1, stored.ReadByte());
    }

    [Fact]
    public async Task A_broken_download_leaves_no_file()
    {
        await Assert.ThrowsAsync<IOException>(() => _files.SaveAsync(_recipe, "card.pdf", new BrokenStream(), Ct));

        Assert.False(await _files.ExistsAsync(_recipe, "card.pdf", Ct));
        Assert.Empty(Directory.GetFiles(_folder, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData("../secret.txt")]
    [InlineData("..\\secret.txt")]
    [InlineData("a/b.jpg")]
    [InlineData("/etc/passwd")]
    [InlineData("a\0.jpg")]
    public async Task A_name_cannot_leave_the_folder(string name)
    {
        File.WriteAllText(Path.Combine(_folder, "secret.txt"), "x");

        await Assert.ThrowsAsync<ArgumentException>(() => _files.SaveAsync(_recipe, name, new MemoryStream([1]), Ct));
        Assert.False(await _files.ExistsAsync(_recipe, name, Ct));
        Assert.Null(await _files.OpenReadAsync(_recipe, name, Ct));
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            Task.FromException(new IOException("connection lost"));
    }
}
