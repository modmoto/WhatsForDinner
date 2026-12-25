using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Ports;

/// <summary>Stores rating, favorite and block only.</summary>
public interface IRecipeRecordRepository
{
    Task<IReadOnlyList<RecipeRecord>> ListAsync(Guid householdId, CancellationToken ct = default);

    Task SaveAsync(RecipeRecord record, CancellationToken ct = default);
}
