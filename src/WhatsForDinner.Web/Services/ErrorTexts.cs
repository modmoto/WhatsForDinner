using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Web.Services;

/// <summary>The German text for an error code of the server.</summary>
public static class ErrorTexts
{
    public const string Unknown = "Die Eingabe wurde nicht angenommen.";

    public static string For(string? code) => Enum.TryParse<DomainError>(code, out var error)
        ? error switch
        {
            DomainError.GreetingNameMissing => "Bitte gib einen Namen ein.",
            DomainError.GreetingNameTooLong => $"Ein Name hat höchstens {Greeting.MaxNameLength} Zeichen.",
            _ => Unknown,
        }
        : Unknown;
}
