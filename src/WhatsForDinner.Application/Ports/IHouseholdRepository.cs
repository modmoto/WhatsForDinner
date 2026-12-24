using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Ports;

public interface IHouseholdRepository
{
    Task<Household?> FindByMemberAsync(string userId, CancellationToken ct = default);

    Task<Household?> FindAsync(Guid id, CancellationToken ct = default);

    /// <summary>False when one of the members already belongs to a household.</summary>
    Task<bool> TryAddAsync(Household household, CancellationToken ct = default);

    Task SaveAsync(Household household, CancellationToken ct = default);
}
