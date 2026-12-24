using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>Always more than zero and never rounded; "to taste" is an ingredient without an amount.</summary>
public sealed record Amount
{
    public Amount(decimal value, Unit unit)
    {
        if (value <= 0) throw new DomainException(DomainError.AmountNotPositive);
        (Value, Unit) = (value, unit);
    }

    public decimal Value { get; }
    public Unit Unit { get; }

    /// <summary>Spoons and l in ml, kg in g, so they add up; everything else unchanged.</summary>
    public Amount Converted =>
        Unit == Unit.Tablespoon ? new(Value * Unit.MillilitersPerTablespoon, Unit.Milliliter)
        : Unit == Unit.Teaspoon ? new(Value * Unit.MillilitersPerTeaspoon, Unit.Milliliter)
        : Unit == Unit.Liter ? new(Value * 1000, Unit.Milliliter)
        : Unit == Unit.Kilogram ? new(Value * 1000, Unit.Gram)
        : this;

    /// <summary>The generated one would print Converted for ever.</summary>
    public override string ToString() => $"{Value} {Unit}";
}
