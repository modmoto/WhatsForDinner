using System.Text;
using System.Text.RegularExpressions;

namespace WhatsForDinner.Adapters.Ingredients;

/// <summary>A mix of the list: every name it goes by and what is in it.</summary>
internal sealed record SpiceMixText(IReadOnlyList<string> Names, IReadOnlyList<string> Parts);

/// <summary>
/// The README of github.com/Schischu/hello_fresh_gewuerze: "- Name (other name)" with "  * a, b, c" below. It is
/// written by others, so what does not fit is left out instead of failing.
/// </summary>
internal static partial class SpiceMixFile
{
    // what industry adds and no kitchen needs
    private static readonly string[] Additives =
        ["maltodextrin", "würze", "extrakt", "aroma", "schwefeldioxid", "sonnenblumenöl", "gewürzzubereitung"];

    public static IReadOnlyList<SpiceMixText> Read(string markdown)
    {
        List<(string Title, List<string> Lines)> mixes = [];
        foreach (var line in markdown.Split('\n').Select(l => l.TrimEnd()))
        {
            if (line.StartsWith("- ")) mixes.Add((line[2..].Trim(), []));
            else if (mixes.Count > 0 && line.TrimStart().StartsWith("* ")) mixes[^1].Lines.Add(line.TrimStart()[2..]);
        }

        return
        [
            .. mixes.Select(m => new SpiceMixText(
                    [.. m.Title.Split(['(', ')'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)],
                    // a mix can have a line of prose besides its list: the longest one is the list
                    m.Lines.Where(l => !l.StartsWith("Alternative") && !l.StartsWith("vgl") && !l.StartsWith("von "))
                        .Select(PartsOf).MaxBy(p => p.Count) ?? []))
                .Where(m => m.Parts.Count > 1),
        ];
    }

    /// <summary>"Gewürze (a, b)" stands for a and b; other brackets only explain the name before them.</summary>
    private static List<string> PartsOf(string line) =>
    [
        .. TopLevel(line.Replace("*", "")).SelectMany(part =>
            {
                var open = part.IndexOf('(');
                if (open < 0) return [part];
                var name = part[..open];
                return IsGroup(name) ? TopLevel(part[(open + 1)..].TrimEnd(')', ' ')) : [name];
            })
            .Select(p => Percentage().Replace(p, "").Trim())
            .Where(p => p.Length > 0 && !Additives.Any(a => p.Contains(a, StringComparison.OrdinalIgnoreCase))),
    ];

    private static bool IsGroup(string name) =>
        name.StartsWith("Gewürze") || name.StartsWith("Kräuter") || name.StartsWith("Gemüse");

    private static List<string> TopLevel(string list)
    {
        List<string> parts = [];
        var part = new StringBuilder();
        var depth = 0;
        foreach (var c in list)
        {
            if (c == '(') depth++;
            if (c == ')') depth--;
            if (c == ',' && depth == 0)
            {
                parts.Add(part.ToString().Trim());
                part.Clear();
            }
            else part.Append(c);
        }

        parts.Add(part.ToString().Trim());
        return parts;
    }

    [GeneratedRegex(@"\(?\d+\s*%\)?")]
    private static partial Regex Percentage();
}
