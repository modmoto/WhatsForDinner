using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryShoppingTickRepository : IShoppingTickRepository
{
    private readonly Dictionary<(Guid Household, IsoWeek Week, string Key), Tick> _ticks = [];

    public Task<IReadOnlyDictionary<string, Tick>> ListAsync(
        Guid householdId, IsoWeek week, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, Tick>>(_ticks
            .Where(t => t.Key.Household == householdId && t.Key.Week == week)
            .ToDictionary(t => t.Key.Key, t => t.Value));

    public Task SaveAsync(Guid householdId, IsoWeek week, string key, Tick tick, CancellationToken ct = default)
    {
        _ticks[(householdId, week, key)] = tick;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid householdId, IsoWeek week, string key, CancellationToken ct = default)
    {
        _ticks.Remove((householdId, week, key));
        return Task.CompletedTask;
    }
}
