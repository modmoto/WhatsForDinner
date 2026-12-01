using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Greetings;

public enum GreetingSource
{
    App,
    Sync,
}

public sealed class Greeting
{
    public const int MaxNameLength = 50;

    private Greeting(Guid id, string name, GreetingSource source, DateTimeOffset createdAt) =>
        (Id, Name, Source, CreatedAt) = (id, name, source, createdAt);

    public Guid Id { get; }
    public string Name { get; }
    public GreetingSource Source { get; }
    public DateTimeOffset CreatedAt { get; }
    public string Text => $"Hello {Name}!";

    public static Greeting Create(string? name, GreetingSource source, DateTimeOffset now)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException("Please enter a name.");
        if (trimmed.Length > MaxNameLength) throw new DomainException($"A name has at most {MaxNameLength} characters.");
        return new Greeting(Guid.NewGuid(), trimmed, source, now);
    }

    /// <summary>For the persistence adapter: a stored greeting was valid when it was created.</summary>
    public static Greeting Restore(Guid id, string name, GreetingSource source, DateTimeOffset createdAt) =>
        new(id, name, source, createdAt);
}
