using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryGreetingRepository : IGreetingRepository
{
    private readonly List<Greeting> _greetings = [];

    public Task AddAsync(Greeting greeting, CancellationToken ct = default)
    {
        _greetings.Add(greeting);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Greeting>> LatestAsync(int count, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Greeting>>([.. _greetings.OrderByDescending(g => g.CreatedAt).Take(count)]);

    public Task<bool> ExistsAsync(string name, GreetingSource source, CancellationToken ct = default) =>
        Task.FromResult(_greetings.Any(g => g.Name == name && g.Source == source));
}
