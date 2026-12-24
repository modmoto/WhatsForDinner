using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Greetings;
using WhatsForDinner.Domain.Households;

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
            DomainError.DishesPerWeekOutOfRange =>
                $"Wähle 1 bis {HouseholdSettings.MaxDishesPerWeek} Gerichte pro Woche.",
            DomainError.ServingsOutOfRange => $"Wähle 1 bis {HouseholdSettings.MaxServings} Portionen.",
            DomainError.FewerProposalsThanDishes => "Wähle mindestens so viele Vorschläge wie Gerichte pro Woche.",
            DomainError.RecipeNameMissing => "Bitte gib dem Rezept einen Namen.",
            DomainError.StepTextMissing => "Bitte beschreibe jeden Schritt.",
            DomainError.IngredientNameMissing => "Bitte gib jeder Zutat einen Namen.",
            DomainError.AmountNotPositive => "Eine Menge muss größer als 0 sein.",
            DomainError.UnitMissing => "Bitte gib zu jeder Menge eine Einheit an.",
            _ => Unknown,
        }
        : Unknown;
}
