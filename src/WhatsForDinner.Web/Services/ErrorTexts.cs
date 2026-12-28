using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Web.Services;

/// <summary>The German text for an error code of the server.</summary>
public static class ErrorTexts
{
    public const string Unknown = "Die Eingabe wurde nicht angenommen.";

    public static string For(string? code) => Enum.TryParse<DomainError>(code, out var error)
        ? error switch
        {
            DomainError.DishesPerWeekOutOfRange =>
                $"Wähle 1 bis {HouseholdSettings.MaxDishesPerWeek} Gerichte pro Woche.",
            DomainError.ServingsOutOfRange => $"Wähle 1 bis {HouseholdSettings.MaxServings} Portionen.",
            DomainError.FewerProposalsThanDishes => "Wähle mindestens so viele Vorschläge wie Gerichte pro Woche.",
            DomainError.RecipeNameMissing => "Bitte gib dem Rezept einen Namen.",
            DomainError.StepTextMissing => "Bitte beschreibe jeden Schritt.",
            DomainError.IngredientNameMissing => "Bitte gib jeder Zutat einen Namen.",
            DomainError.MergeNotPossible => "Diese beiden Zutaten lassen sich nicht zusammenlegen.",
            DomainError.AmountNotPositive => "Eine Menge muss größer als 0 sein.",
            DomainError.UnitMissing => "Bitte gib zu jeder Menge eine Einheit an.",
            DomainError.DietUnknown => "Diese Ernährungsform gibt es nicht.",
            DomainError.AllergenUnknown => "Dieses Allergen gibt es nicht.",
            DomainError.IngredientUnknown => "Diese Zutat gibt es nicht.",
            DomainError.DishWishUnknown => "Diesen Wunsch gibt es nicht.",
            DomainError.MixTooLong => $"Wähle höchstens {HouseholdSettings.MaxDishesPerWeek} Wünsche.",
            DomainError.WeekNotOpen => "Diese Woche kann noch nicht geplant werden.",
            DomainError.WeekOver => "Diese Woche ist schon vorbei.",
            DomainError.DishNotPlanned => "Dieses Gericht steht nicht mehr im Wochenplan.",
            DomainError.WeekFull => "Diese Woche ist schon voll.",
            DomainError.RecipeNotAllowed => "Dieses Gericht passt nicht zu eurem Profil.",
            DomainError.TickUnknown => "Das kannst du hier nicht abhaken.",
            DomainError.ItemNotOnList => "Das steht nicht mehr auf der Einkaufsliste.",
            DomainError.InvitationInvalid => "Die Einladung ist abgelaufen oder wurde schon benutzt.",
            DomainError.AlreadyMember => "Du gehörst schon zu diesem Haushalt.",
            DomainError.CannotRemoveYourself => "Dich selbst kannst du nicht entfernen.",
            DomainError.MemberUnknown => "Diese Person gehört nicht mehr zum Haushalt.",
            DomainError.RatingOutOfRange => $"Wähle 1 bis {RecipeRecord.MaxRating} Sterne.",
            DomainError.UnitDoesNotFit => "Gib die Menge in g, kg, ml, l oder Packungen an.",
            DomainError.AmountTooLarge => "So viel kann nicht zu Hause sein. Prüfe Menge und Einheit.",
            DomainError.NotForPantry => "Das gehört nicht in den Vorrat.",
            DomainError.NotInPantry => "Das ist nicht mehr im Vorrat.",
            DomainError.TextTooLong => "Ein Text ist zu lang.",
            DomainError.TooManyEntries =>
                $"Höchstens {OwnRecipeDraft.MaxIngredients} Zutaten und {OwnRecipeDraft.MaxSteps} Schritte.",
            DomainError.CookingTimeOutOfRange => "Prüfe die Zubereitungszeit.",
            DomainError.CaloriesOutOfRange => "Prüfe die Kalorien.",
            DomainError.UnitUnknown => "Diese Einheit gibt es nicht.",
            DomainError.IngredientAmountTooLarge => "Eine Menge ist zu groß.",
            DomainError.TooManyRecipes => "Mehr eigene Rezepte sind nicht möglich.",
            DomainError.PhotoTooLarge => $"Das Foto darf höchstens {Photo.MaxBytes / 1024 / 1024} MB groß sein.",
            DomainError.PhotoTypeNotAllowed => "Nimm ein Foto als JPEG, PNG oder WebP.",
            DomainError.PushSubscriptionInvalid => "Dieses Gerät kann keine Erinnerungen bekommen.",
            _ => Unknown,
        }
        : Unknown;
}
