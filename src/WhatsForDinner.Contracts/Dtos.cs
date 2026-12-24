namespace WhatsForDinner.Contracts;

public sealed record ErrorDto(string Code);

public sealed record AuthConfigDto(string Authority, string ClientId, IReadOnlyList<string> Scopes);

/// <summary>ProposalCount null: as many as the menu of the week has.</summary>
public sealed record HouseholdSettingsDto(int DishesPerWeek, int DefaultServings, int? ProposalCount);

/// <summary>
/// Diet: Vegetarian, Vegan or null for everything. AvoidTraces: allergies also rule out "may contain traces".
/// NeverEat: ids of ingredients.
/// </summary>
public sealed record DietProfileDto(
    string? Diet, IReadOnlyList<string> Allergies, bool AvoidTraces, IReadOnlyList<string> NeverEat);

/// <summary>An ingredient to choose; Aliases are other names to find it by.</summary>
public sealed record IngredientChoiceDto(string Id, string Name, IReadOnlyList<string> Aliases);

/// <summary>Latest null: never run.</summary>
public sealed record SyncStatusDto(SyncRunDto? Latest);

/// <summary>State: Running, Done, Refused or Failed.</summary>
public sealed record SyncRunDto(
    DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string State, int Weeks, int Dishes, int PagesRead,
    int NewRecipes, int ChangedRecipes, int Failures, IReadOnlyList<string> Failed);

/// <summary>Names: how many different ones the recipes use, the unknown ones included.</summary>
public sealed record UnknownIngredientsDto(int Names, IReadOnlyList<UnknownIngredientDto> Unknown);

/// <summary>MissingParts: what the catalogue lacks, only a part of the name for "A/B".</summary>
public sealed record UnknownIngredientDto(string Name, IReadOnlyList<string> MissingParts, int Recipes);

/// <summary>Hidden: how many more the menu has that the diet profile does not allow.</summary>
public sealed record WeekRecipesDto(int Year, int Week, IReadOnlyList<RecipeCardDto> Recipes, int Hidden);

/// <summary>Picture URLs are signed and expire after a while, as all file URLs of a recipe.</summary>
public sealed record RecipeCardDto(
    Guid Id, string Name, string? Headline, string? PictureUrl, int? Minutes, int? Calories);

/// <summary>Calories are per serving. Allergens null: neither the source nor the ingredients say anything.</summary>
public sealed record RecipeDto(
    Guid Id, string Name, string? Headline, string? PictureUrl, string? CardUrl, int? Minutes, int? Calories,
    AllergensDto? Allergens, int Servings, IReadOnlyList<int> ServingChoices,
    IReadOnlyList<IngredientDto> Ingredients, IReadOnlyList<StepDto> Steps);

/// <summary>
/// Contained also holds the allergens known of the ingredients. FromSource false: the source gives no data.
/// </summary>
public sealed record AllergensDto(
    IReadOnlyList<string> Contained, IReadOnlyList<string> Traces, bool HasUnspecifiedTraces, bool FromSource);

/// <summary>One amount per serving choice; null: to taste.</summary>
public sealed record IngredientDto(string Name, IReadOnlyList<AmountDto?> Amounts);

public sealed record AmountDto(decimal Value, string Unit);

public sealed record StepDto(string Text, string? PictureUrl);
