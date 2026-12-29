using System.Text.RegularExpressions;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Prices;

/// <summary>
/// Which products of a shop's search are the ingredient itself. A German product name ends with what it is:
/// "Knoblauch Baguette" is bread. Strict on purpose, no price is better than a wrong one.
/// </summary>
public static partial class ProductMatch
{
    // may stand after the word that says what it is
    private static readonly HashSet<string> Descriptions =
    [
        "bio", "rot", "rote", "gelb", "gelbe", "grün", "grüne", "weiß", "braun", "mild", "scharf", "fein", "feine",
        "frisch", "natur", "klassisch", "classic", "original", "gehackt", "passiert", "gerieben", "gemahlen", "getrocknet",
        "lose", "netz", "bund", "schale", "packung", "beutel", "dose", "glas", "flasche", "stück", "xxl", "fettarm",
        "klasse", "i", "ii", "haltbar", "fett", "mehrweg", "einweg", "vegan", "premium",
    ];

    // in front of the word they do not make another product of it
    private static readonly string[] Prefixes =
        ["speise", "frisch", "frische", "voll", "rispen", "tafel", "bio", "jod", "salat", "gemüse"];

    private static readonly string[] Endings = ["", "n", "e", "en", "s"];

    // shops sort these differently than a kitchen does
    private static readonly Aisle[][] Neighbours =
    [
        [Aisle.Dairy, Aisle.Chilled],
        [Aisle.Meat, Aisle.Chilled],
        [Aisle.Fish, Aisle.Chilled],
        [Aisle.PastaAndGrains, Aisle.Chilled],
        [Aisle.CansAndJars, Aisle.SaucesAndOils],
        [Aisle.Spices, Aisle.Baking],
        [Aisle.Baking, Aisle.PastaAndGrains],
        [Aisle.Baking, Aisle.Spreads],
    ];

    /// <summary>Aisle: of the ingredient, null for an unknown one.</summary>
    public static IReadOnlyList<ShopProduct> Of(IEnumerable<string> names, IEnumerable<ShopProduct> products,
        Aisle? aisle = null)
    {
        List<string[]> wanted = [.. names.Select(Words).Where(w => w.Length > 0)];
        return [.. products.Where(p => Fits(p.Aisle, aisle) && wanted.Any(w => Is(p.Name, w)))];
    }

    private static bool Fits(Aisle? shop, Aisle? wanted) =>
        shop is null || (shop != Aisle.NotBought
            && (wanted is null || shop == wanted
                || Neighbours.Any(n => n.Contains(shop.Value) && n.Contains(wanted.Value))));

    private static bool Is(string product, string[] wanted)
    {
        // what follows a comma or a bracket describes it: "Tomaten, gehackt"
        var words = Words(product.Split([", ", " ("], StringSplitOptions.None)[0]);
        var head = words.Length - 1;
        while (head >= 0 && Descriptions.Contains(words[head])) head--;
        // some shops write apart what is one word: "Rinder Hackfleisch"
        if (head < 0 || !(Same(words[head], wanted[^1])
                          || (head > 0 && Same(words[head - 1] + words[head], wanted[^1])))) return false;
        if (product.Contains('&')) return false;
        if (words.Take(head).Any(w => w is "mit" or "ohne" or "für" or "in" or "aus")) return false;
        return wanted[..^1].All(part => words.Any(w => Same(w, part)));
    }

    private static bool Same(string word, string wanted)
    {
        foreach (var ending in Endings)
        {
            if (word == wanted + ending || wanted == word + ending) return true;
            if (Prefixes.Any(p => word == p + wanted + ending)) return true;
        }

        return false;
    }

    private static string[] Words(string text) =>
        [.. Word().Matches(Sizes().Replace(text.ToLowerInvariant(), " ")).Select(m => m.Value)];

    [GeneratedRegex(@"(\d+\s*x\s*)?\d+(?:[.,]\d+)?[\s-]*(%|(kg|g|ml|l|stück|stk|st)\b)")]
    private static partial Regex Sizes();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
