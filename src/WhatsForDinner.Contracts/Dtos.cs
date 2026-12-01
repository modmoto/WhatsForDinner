namespace WhatsForDinner.Contracts;

public sealed record GreetingDto(Guid Id, string Text, string Source, DateTimeOffset CreatedAt);

public sealed record SayHelloDto(string? Name);

public sealed record ErrorDto(string Message);

public sealed record AuthConfigDto(string Authority, string ClientId, IReadOnlyList<string> Scopes);

public sealed record MeDto(string? Name, bool IsAdmin);
