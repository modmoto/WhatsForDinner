namespace WhatsForDinner.Domain.Common;

/// <summary>Which business rule was broken; the UI turns it into a text.</summary>
public enum DomainError
{
    GreetingNameMissing,
    GreetingNameTooLong,
    DishesPerWeekOutOfRange,
    ServingsOutOfRange,
    FewerProposalsThanDishes,
}

public sealed class DomainException(DomainError error) : Exception(error.ToString())
{
    public DomainError Error { get; } = error;
}
