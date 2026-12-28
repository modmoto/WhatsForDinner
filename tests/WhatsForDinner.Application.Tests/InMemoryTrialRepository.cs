using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Tests;

public sealed class InMemoryTrialRepository : ITrialRepository
{
    private readonly Dictionary<string, Trial> _trials = [];

    public Task<Trial> StartOrFindAsync(string userId, DateTimeOffset now, CancellationToken ct = default)
    {
        _trials.TryAdd(userId, new Trial(userId, now));
        return Task.FromResult(_trials[userId]);
    }

    public Task<Trial?> FindAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(_trials.GetValueOrDefault(userId));

    public Task ApproveAsync(string userId, CancellationToken ct = default)
    {
        if (_trials.TryGetValue(userId, out var trial)) _trials[userId] = trial with { Approved = true };
        return Task.CompletedTask;
    }
}
