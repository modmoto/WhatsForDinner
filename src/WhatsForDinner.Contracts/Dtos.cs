namespace WhatsForDinner.Contracts;

public sealed record ErrorDto(string Code);

public sealed record AuthConfigDto(string Authority, string ClientId, IReadOnlyList<string> Scopes);

/// <summary>ProposalCount null: as many as the menu of the week has.</summary>
public sealed record HouseholdSettingsDto(int DishesPerWeek, int DefaultServings, int? ProposalCount);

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
