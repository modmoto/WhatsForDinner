using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>Kitchen unit. One we do not know keeps the name the source gives it, so no amount gets lost.</summary>
public sealed record Unit
{
    public static readonly Unit Gram = new("g");
    public static readonly Unit Milliliter = new("ml");
    public static readonly Unit Tablespoon = new("tbsp");
    public static readonly Unit Teaspoon = new("tsp");
    public static readonly Unit Piece = new("piece");
    public static readonly Unit Pack = new("pack");
    public static readonly Unit Sprig = new("sprig");

    private Unit(string code) => Code = code;

    public string Code { get; }

    public static Unit Of(string? code)
    {
        var trimmed = code?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.UnitMissing);
        return new Unit(trimmed);
    }

    public override string ToString() => Code;
}
