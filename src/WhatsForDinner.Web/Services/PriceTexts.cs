using System.Globalization;

namespace WhatsForDinner.Web.Services;

public static class PriceTexts
{
    private static readonly NumberFormatInfo German = new() { NumberDecimalSeparator = "," };

    public static string Euro(decimal value) => $"{value.ToString("0.00", German)} €";

    public static string Shop(string code) => code == "Rewe" ? "REWE" : code;
}
