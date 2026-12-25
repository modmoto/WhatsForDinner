using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Layout;

/// <summary>The sizes of a picture for the browser to choose from.</summary>
public static class PictureSources
{
    public static string Scaled(string url, int width) => $"{url}&w={width}";

    public static string Set(string url, int originalWidth) => string.Join(", ", PictureWidths.All
        .Where(width => width < originalWidth)
        .Select(width => $"{Scaled(url, width)} {width}w")
        .Append($"{url} {originalWidth}w"));
}
