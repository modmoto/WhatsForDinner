namespace WhatsForDinner.Contracts;

public sealed record GreetingDto(Guid Id, string Name, string Source, DateTimeOffset CreatedAt);

public sealed record SayHelloDto(string? Name);

public sealed record ErrorDto(string Code);

public sealed record AuthConfigDto(string Authority, string ClientId, IReadOnlyList<string> Scopes);

/// <summary>ProposalCount null: as many as the menu of the week has.</summary>
public sealed record HouseholdSettingsDto(int DishesPerWeek, int DefaultServings, int? ProposalCount);

public sealed record MeDto(string? Name, bool IsAdmin);
