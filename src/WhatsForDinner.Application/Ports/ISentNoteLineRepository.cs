using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

/// <summary>What was appended to the household's note, per week and item.</summary>
public interface ISentNoteLineRepository
{
    /// <summary>By the key of the item.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<Amount>>> ListAsync(
        Guid householdId, IsoWeek week, CancellationToken ct = default);

    /// <summary>Replaces what is stored for these items and keeps the others.</summary>
    Task SaveAsync(Guid householdId, IsoWeek week, IReadOnlyDictionary<string, IReadOnlyList<Amount>> lines,
        CancellationToken ct = default);
}
