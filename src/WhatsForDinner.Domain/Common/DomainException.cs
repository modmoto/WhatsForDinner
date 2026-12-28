namespace WhatsForDinner.Domain.Common;

/// <summary>Which business rule was broken; the UI turns it into a text.</summary>
public enum DomainError
{
    DishesPerWeekOutOfRange,
    ServingsOutOfRange,
    FewerProposalsThanDishes,
    RecipeNameMissing,
    StepTextMissing,
    IngredientNameMissing,
    AmountNotPositive,
    UnitMissing,
    DietUnknown,
    AllergenUnknown,
    IngredientUnknown,
    DishWishUnknown,
    MixTooLong,
    WeekNotOpen,
    WeekOver,
    DishNotPlanned,
    WeekFull,
    RecipeNotAllowed,
    TickUnknown,
    ItemNotOnList,
    InvitationInvalid,
    AlreadyMember,
    CannotRemoveYourself,
    MemberUnknown,
    RatingOutOfRange,
    UnitDoesNotFit,
    AmountTooLarge,
    NotForPantry,
    NotInPantry,
    TextTooLong,
    TooManyEntries,
    CookingTimeOutOfRange,
    CaloriesOutOfRange,
    UnitUnknown,
    IngredientAmountTooLarge,
    TooManyRecipes,
    PhotoTooLarge,
    PhotoTypeNotAllowed,
    PushSubscriptionInvalid,

    MergeNotPossible,
}

public sealed class DomainException(DomainError error) : Exception(error.ToString())
{
    public DomainError Error { get; } = error;
}
