using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemorySentNoteLineRepository : ISentNoteLineRepository
{
    private readonly Dictionary<(Guid Household, IsoWeek Week, string Key), IReadOnlyList<Amount>> _lines = [];

    public Task<IReadOnlyDictionary<string, IReadOnlyList<Amount>>> ListAsync(
        Guid householdId, IsoWeek week, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<Amount>>>(_lines
            .Where(l => l.Key.Household == householdId && l.Key.Week == week)
            .ToDictionary(l => l.Key.Key, l => l.Value));

    public Task SaveAsync(Guid householdId, IsoWeek week, IReadOnlyDictionary<string, IReadOnlyList<Amount>> lines,
        CancellationToken ct = default)
    {
        foreach (var (key, amounts) in lines) _lines[(householdId, week, key)] = amounts;
        return Task.CompletedTask;
    }
}
