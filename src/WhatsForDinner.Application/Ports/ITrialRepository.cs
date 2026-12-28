using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Ports;

public interface ITrialRepository
{
    /// <summary>The trial of the user; the first call starts it.</summary>
    Task<Trial> StartOrFindAsync(string userId, DateTimeOffset now, CancellationToken ct = default);

    Task<Trial?> FindAsync(string userId, CancellationToken ct = default);

    /// <summary>Nothing happens for a user without a trial.</summary>
    Task ApproveAsync(string userId, CancellationToken ct = default);
}
