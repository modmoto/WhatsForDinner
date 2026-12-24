using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Ports;

/// <summary>Each tick is stored on its own, so people shopping together do not undo each other's.</summary>
public interface IShoppingTickRepository
{
    /// <summary>By the key of the item.</summary>
    Task<IReadOnlyDictionary<string, Tick>> ListAsync(Guid householdId, IsoWeek week, CancellationToken ct = default);

    Task SaveAsync(Guid householdId, IsoWeek week, string key, Tick tick, CancellationToken ct = default);

    Task RemoveAsync(Guid householdId, IsoWeek week, string key, CancellationToken ct = default);
}
