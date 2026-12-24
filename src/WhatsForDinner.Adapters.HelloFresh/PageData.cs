using System.Text.Json;
using System.Text.RegularExpressions;

namespace WhatsForDinner.Adapters.HelloFresh;

/// <summary>The JSON a HelloFresh page is built from. Unofficial, so it can change at any time.</summary>
internal static partial class PageData
{
    [GeneratedRegex("""<script id="__NEXT_DATA__"[^>]*>(.*?)</script>""", RegexOptions.Singleline)]
    private static partial Regex Script();

    public static T Read<T>(string html)
    {
        var script = Script().Match(html);
        if (!script.Success) throw new InvalidDataException("The page holds no data.");

        var page = JsonSerializer.Deserialize<Root<T>>(script.Groups[1].Value, JsonSerializerOptions.Web);
        return page?.Props?.PageProps is { SsrPayload: { } payload }
            ? payload
            : throw new InvalidDataException("The page's data has an unknown format.");
    }

    private sealed record Root<T>(Props<T>? Props);

    private sealed record Props<T>(Payload<T>? PageProps);

    private sealed record Payload<T>(T? SsrPayload);
}
