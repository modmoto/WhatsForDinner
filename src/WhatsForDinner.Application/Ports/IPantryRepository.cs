using WhatsForDinner.Domain.Pantry;

namespace WhatsForDinner.Application.Ports;

/// <summary>One item per household and ingredient, each stored on its own.</summary>
public interface IPantryRepository
{
    Task<IReadOnlyList<PantryItem>> ListAsync(Guid householdId, CancellationToken ct = default);

    Task SaveAsync(PantryItem item, CancellationToken ct = default);

    Task RemoveAsync(Guid householdId, string ingredientId, CancellationToken ct = default);
}
