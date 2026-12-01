using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class GreetingDoc
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public GreetingSource Source { get; set; }
    public DateTime CreatedAt { get; set; }
}

internal sealed class GreetingRepository(MongoContext context) : IGreetingRepository
{
    public Task AddAsync(Greeting greeting, CancellationToken ct = default) =>
        context.Greetings.InsertOneAsync(new GreetingDoc
        {
            Id = greeting.Id,
            Name = greeting.Name,
            Source = greeting.Source,
            CreatedAt = greeting.CreatedAt.UtcDateTime,
        }, cancellationToken: ct);

    public async Task<IReadOnlyList<Greeting>> LatestAsync(int count, CancellationToken ct = default)
    {
        var docs = await context.Greetings.Find(_ => true).SortByDescending(d => d.CreatedAt).Limit(count).ToListAsync(ct);
        return [.. docs.Select(d => Greeting.Restore(d.Id, d.Name, d.Source, new DateTimeOffset(d.CreatedAt, TimeSpan.Zero)))];
    }

    public Task<bool> ExistsAsync(string name, GreetingSource source, CancellationToken ct = default) =>
        context.Greetings.Find(d => d.Name == name && d.Source == source).AnyAsync(ct);
}
