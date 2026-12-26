using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using WhatsForDinner.Adapters.Files;
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Application;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public sealed class RecipeFileEndpointsTests : IAsyncLifetime
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wfd-files-").FullName;
    private readonly Guid _recipe = Guid.NewGuid();
    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private RecipeFileLinks _links = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddApplication().AddRecipeFiles(new FilesOptions { Path = _folder });
        _app = builder.Build();
        _app.MapRecipeFiles();
        await _app.StartAsync(Ct);
        _http = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
        _links = _app.Services.GetRequiredService<RecipeFileLinks>();
        await _app.Services.GetRequiredService<IRecipeFiles>()
            .SaveAsync(_recipe, "card.pdf", new MemoryStream([1, 2, 3]), Ct);
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task A_signed_link_loads_the_file_without_a_token()
    {
        var response = await _http.GetAsync(_links.UrlFor(_recipe, "card.pdf"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal([1, 2, 3], await response.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task A_changed_or_unsigned_link_is_refused()
    {
        var url = _links.UrlFor(_recipe, "card.pdf");

        Assert.Equal(HttpStatusCode.Forbidden,
            (await _http.GetAsync(url.Replace("card.pdf", "other.pdf"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync(url.Split('?')[0], Ct)).StatusCode);
    }

    [Fact]
    public async Task A_picture_is_narrowed_to_a_known_width_only()
    {
        using var bitmap = new SKBitmap(1200, 800);
        using var jpg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        var files = _app.Services.GetRequiredService<IRecipeFiles>();
        await files.SaveAsync(_recipe, "picture.jpg", jpg.AsStream(), Ct);
        var url = _links.UrlFor(_recipe, "picture.jpg");

        var small = await _http.GetAsync(url + "&w=400", Ct);
        using var scaled = SKBitmap.Decode(await small.Content.ReadAsByteArrayAsync(Ct));
        Assert.Equal("image/webp", small.Content.Headers.ContentType!.MediaType);
        Assert.Equal((400, 267), (scaled.Width, scaled.Height));

        var other = await _http.GetAsync(url + "&w=401", Ct);
        Assert.Equal("image/jpeg", other.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task A_preview_is_a_tiny_picture()
    {
        using var bitmap = new SKBitmap(1200, 800);
        using var jpg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        await _app.Services.GetRequiredService<IRecipeFiles>().SaveAsync(_recipe, "picture.jpg", jpg.AsStream(), Ct);
        var pictures = _app.Services.GetRequiredService<IRecipePictures>();

        using var preview = SKBitmap.Decode(pictures.Preview(_recipe, "picture.jpg"));

        Assert.Equal((24, 16), (preview.Width, preview.Height));
        Assert.Null(pictures.Preview(_recipe, "missing.jpg"));
    }

    [Fact]
    public async Task A_missing_file_is_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound,
            (await _http.GetAsync(_links.UrlFor(_recipe, "picture.jpg"), Ct)).StatusCode);
}
