using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

/// <summary>Amounts to set by a tap instead of typing them.</summary>
public static class StockSteps
{
    public static Amount Half(Amount pack) => new(pack.Value / 2, pack.Unit);

    /// <summary>One step more or less: a piece or pack, else a quarter of the usual pack.</summary>
    public static Amount Stepped(Amount? rest, Amount? pack, int direction)
    {
        var unit = pack?.Unit ?? rest?.Converted.Unit ?? Unit.Piece;
        var value = rest is not null && rest.Converted.Unit == unit ? rest.Converted.Value : 0;
        var step = pack is null || unit == Unit.Piece ? 1 : pack.Value / 4;
        return new Amount(Math.Max(0, value + direction * step), unit);
    }
}
