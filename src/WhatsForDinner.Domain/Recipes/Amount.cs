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
}
