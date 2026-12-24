using System.Globalization;

namespace WhatsForDinner.Contracts;

/// <summary>The German texts for amounts, the same in the app and in the text of the shopping list.</summary>
public static class AmountTexts
{
    private static readonly NumberFormatInfo German = new() { NumberDecimalSeparator = "," };

    public static string Of(AmountDto amount) =>
        $"{amount.Value.ToString("0.##", German)} {Unit(amount.Unit, amount.Value > 1)}";

    /// <summary>Amounts whose units do not convert.</summary>
    public static string Of(IEnumerable<AmountDto> amounts) => string.Join(" + ", amounts.Select(Of));

    /// <summary>A unit we do not know already has the source's German name.</summary>
    public static string Unit(string code, bool several = false) => code switch
    {
        "tbsp" => "EL",
        "tsp" => "TL",
        "piece" => "Stück",
        "pack" => several ? "Packungen" : "Packung",
        "sprig" => several ? "Zweige" : "Zweig",
        _ => code,
    };
}
