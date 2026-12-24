using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Rest;

namespace WhatsForDinner.Adapters.Tests;

public sealed class UploadEndpointsTests : IAsyncLifetime
{
    private const string Key = "0123456789abcdef0123456789abcdef";
    private readonly string _folder = Directory.CreateTempSubdirectory("wfd-upload-").FullName;
    private readonly Guid _recipe = Guid.NewGuid();
    private WebApplication _app = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddRecipeFiles(new FilesOptions { Path = _folder });
        _app = builder.Build();
        _app.MapUpload(new UploadOptions { Key = Key });
        await _app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    private RemoteRecipeFiles Remote(string key = Key) =>
        new(new HttpClient(), new UploadOptions { Url = _app.Urls.First(), Key = key });

    [Fact]
    public async Task A_file_can_be_stored_read_and_deleted_from_elsewhere()
    {
        var files = Remote();
        Assert.False(await files.ExistsAsync(_recipe, "card.pdf", Ct));

        await files.SaveAsync(_recipe, "card.pdf", new MemoryStream([1, 2, 3]), Ct);

        Assert.True(await files.ExistsAsync(_recipe, "card.pdf", Ct));
        var read = new MemoryStream();
        await using (var file = await files.OpenReadAsync(_recipe, "card.pdf", Ct))
            await file!.CopyToAsync(read, Ct);
        Assert.Equal([1, 2, 3], read.ToArray());
        Assert.True(files.FreeBytes() > 0);

        await files.DeleteAllAsync(_recipe, Ct);
        Assert.False(await files.ExistsAsync(_recipe, "card.pdf", Ct));
    }

    [Fact]
    public async Task A_wrong_key_is_refused() =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Remote(new string('x', 32)).SaveAsync(_recipe, "card.pdf", new MemoryStream([1]), Ct));

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("$(FILES_UPLOAD_KEY)_never_set_in_the_pipeline")]
    public void Without_a_real_key_there_are_no_uploads(string key) =>
        Assert.False(new UploadOptions { Key = key }.HasKey);
}
