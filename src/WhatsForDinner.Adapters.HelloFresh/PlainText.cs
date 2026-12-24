using System.Net;
using System.Text.RegularExpressions;

namespace WhatsForDinner.Adapters.HelloFresh;

internal static partial class PlainText
{
    [GeneratedRegex(@"<br\s*/?>|</(p|li|div|ul|ol)>", RegexOptions.IgnoreCase)]
    private static partial Regex LineEnd();

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"[^\S\n]+")]
    private static partial Regex Spaces();

    /// <summary>One line per paragraph.</summary>
    public static string FromHtml(string? html)
    {
        // line breaks in the markup itself mean nothing
        var text = LineEnd().Replace((html ?? "").ReplaceLineEndings(" "), "\n");
        text = WebUtility.HtmlDecode(Tag().Replace(text, ""));
        var lines = Spaces().Replace(text, " ").Split('\n', StringSplitOptions.TrimEntries);
        return string.Join('\n', lines.Where(l => l.Length > 0));
    }
}
