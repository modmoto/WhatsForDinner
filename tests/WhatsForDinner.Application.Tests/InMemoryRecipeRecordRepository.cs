using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryRecipeRecordRepository : IRecipeRecordRepository
{
    private readonly Dictionary<(Guid, Guid), RecipeRecord> _records = [];

    public Task<IReadOnlyList<RecipeRecord>> ListAsync(Guid householdId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RecipeRecord>>(
            [.. _records.Values.Where(r => r.HouseholdId == householdId)]);

    public Task SaveAsync(RecipeRecord record, CancellationToken ct = default)
    {
        _records[(record.HouseholdId, record.RecipeId)] = record;
        return Task.CompletedTask;
    }
}
