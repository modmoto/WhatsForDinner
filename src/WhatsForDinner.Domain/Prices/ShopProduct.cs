using System.Globalization;
using System.Text.RegularExpressions;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Prices;

public enum Shop
{
    Rewe,
    Aldi,
    Edeka,
}

/// <summary>
/// Price in euros for one pack, without deposit. Pack null: the name does not tell it. Aisle: where the shop has it,
/// null: not known.
/// </summary>
public sealed record ShopProduct(string Name, decimal Price, Amount? Pack, Aisle? Aisle = null)
{
    public static ShopProduct Of(string name, decimal price, Aisle? aisle = null) =>
        new(name, price, PackSize.In(name), aisle);
}

/// <summary>Reads the content of a pack from a product name such as "Passata 500 g" or "6 x 100 ml".</summary>
public static partial class PackSize
{
    public static Amount? In(string name)
    {
        var match = Sized().Matches(name).LastOrDefault();
        if (match is null) return null;
        var value = Number(match.Groups["value"].Value) * (match.Groups["count"].Success
            ? Number(match.Groups["count"].Value)
            : 1);
        var unit = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "stück" or "stk" or "st" => Unit.Piece,
            var code => Unit.Of(code),
        };
        return value > 0 ? new Amount(value, unit).Converted : null;
    }

    private static decimal Number(string text) => decimal.Parse(text.Replace(',', '.'), CultureInfo.InvariantCulture);

    [GeneratedRegex(@"(?:(?<count>\d+)\s*x\s*)?(?<value>\d+(?:[.,]\d+)?)[\s-]*(?<unit>kg|g|ml|l|Stück|Stk|St)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex Sized();
}
