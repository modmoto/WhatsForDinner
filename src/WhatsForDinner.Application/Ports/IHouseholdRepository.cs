using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Ports;

public interface IHouseholdRepository
{
    Task<Household?> FindByMemberAsync(string userId, CancellationToken ct = default);

    Task<Household?> FindAsync(Guid id, CancellationToken ct = default);

    Task<Household?> FindByInvitationAsync(string codeHash, CancellationToken ct = default);

    /// <summary>False when one of the members already belongs to a household.</summary>
    Task<bool> TryAddAsync(Household household, CancellationToken ct = default);

    Task SaveAsync(Household household, CancellationToken ct = default);

    /// <summary>Removes the stored invitation. False: someone else was faster.</summary>
    Task<bool> TryTakeInvitationAsync(Guid householdId, string codeHash, CancellationToken ct = default);

    /// <summary>For a household without members.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
