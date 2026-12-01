namespace WhatsForDinner.Domain.Common;

/// <summary>A business rule was broken; the message is shown to the user.</summary>
public sealed class DomainException(string message) : Exception(message);
