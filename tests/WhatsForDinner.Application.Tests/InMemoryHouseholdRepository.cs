using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryHouseholdRepository : IHouseholdRepository
{
    private readonly Dictionary<Guid, Household> _households = [];

    public int Count => _households.Count;

    public Task<Household?> FindByMemberAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(_households.Values.FirstOrDefault(h => h.Members.Contains(userId)));

    public Task<Household?> FindAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_households.GetValueOrDefault(id));

    public Task<bool> TryAddAsync(Household household, CancellationToken ct = default)
    {
        if (_households.Values.Any(h => h.Members.Intersect(household.Members).Any())) return Task.FromResult(false);
        _households.Add(household.Id, household);
        return Task.FromResult(true);
    }

    public Task SaveAsync(Household household, CancellationToken ct = default)
    {
        _households[household.Id] = household;
        return Task.CompletedTask;
    }
}
