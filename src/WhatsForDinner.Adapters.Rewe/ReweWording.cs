using System.Globalization;
using System.Text.RegularExpressions;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Rewe;

/// <summary>
/// Words an item so that REWE finds the right product. REWE drops words it does not know and searches for the rest:
/// "Korma-Paste" finds vanilla paste, "veganes Hack" finds beef. See the REWE findings in docs/design.md.
/// </summary>
internal static partial class ReweWording
{
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bio Rinderhackfleischzubereitung"] = "Rinderhackfleisch",
        ["Buschbohnen"] = "Prinzessbohnen",
        ["Chipotle Paste"] = "Chipotle",
        ["Demi-glace"] = "Bratenfond",
        ["frische Rote Beete"] = "Rote Beete",
        ["Frischer Butter-Blätterteig"] = "Blätterteig",
        ["Gehackte Tomaten mit Knoblauch und Zwiebeln"] = "gehackte Tomaten",
        ["gemischte Hackfleischzubereitung"] = "Hackfleisch",
        ["Hackfleischzubereitung vom Weiderind"] = "Rinderhackfleisch",
        ["Hähncheninnenbrustfilet"] = "Hähnchenbrustfilet",
        ["Harissa-Paste"] = "Harissa",
        ["Hot-Dog-Brötchen"] = "Hot Dog Brötchen",
        ["Kartoffeln"] = "Speisekartoffeln",
        ["Kartoffeln (Drillinge)"] = "Drillinge",
        ["Kokosmilch"] = "Kokosnussmilch",
        ["Naan-Brot"] = "Naan",
        ["Ofenkartoffel"] = "Speisekartoffeln",
        ["Rosmarinzweig"] = "Rosmarin",
        ["Rote Beete, vorgegart"] = "Rote Beete",
        ["rote Kartoffeln"] = "Speisekartoffeln",
        ["Salsa Verde"] = "Salsaverde",
        ["Schweinelachssteaks"] = "Schweineschnitzel",
        ["Sriracha Sauce"] = "Sriracha",
        ["Sweet Chili Soße"] = "Sweetchilisauce",
        ["Sweet-Chili-Soße"] = "Sweetchilisauce",
        ["Thüringer Rostbratwurst"] = "Rostbratwurst",
        ["vegane Filetstücke Hähnchen-Art"] = "Vegan Hähnchen",
        ["Wildpreiselbeerenmarmelade"] = "Preiselbeeren",
        ["Wildpreiselbeermarmelade"] = "Preiselbeeren",
        ["Zwiebel"] = "Speisezwiebel",
    };

    /// <summary>One line per amount, as units that do not convert cannot share one.</summary>
    public static IEnumerable<string> LinesFor(ShoppingItem item)
    {
        var name = Name(item.Name);
        // recipes count garlic in cloves, a bare number would be bulbs
        return item.Amounts.Count == 0 ? [name] : item.Amounts.Select(a =>
            name == "Knoblauch" && a.Unit == Unit.Piece ? $"{Text(a)} Zehen {name}" : $"{Text(a)} {name}");
    }

    private static string Name(string name)
    {
        if (Known.TryGetValue(name, out var words)) return words;
        // only the uninflected word makes REWE look for vegan products
        var vegan = InflectedVegan().Replace(name, "Vegan ");
        // as one word it finds the product or nothing, but never something else
        return HyphenOrSpaceBeforePaste().Replace(vegan, m => m.Groups[1].Value.ToLowerInvariant());
    }

    /// <summary>Pieces have no unit.</summary>
    private static string Text(Amount amount)
    {
        var value = amount.Value.ToString("0.##", CultureInfo.InvariantCulture);
        if (amount.Unit == Unit.Piece) return value;
        var unit = amount.Unit == Unit.Tablespoon ? "EL"
            : amount.Unit == Unit.Teaspoon ? "TL"
            : amount.Unit == Unit.Pack ? "Packung"
            : amount.Unit == Unit.Sprig ? "Zweige"
            : amount.Unit.Code;
        return $"{value} {unit}";
    }

    [GeneratedRegex(@"^vegane[rsnm]?\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InflectedVegan();

    [GeneratedRegex(@"(?<=\p{L})(?:-| (?=Paste\b))(\p{Lu})", RegexOptions.CultureInvariant)]
    private static partial Regex HyphenOrSpaceBeforePaste();
}
