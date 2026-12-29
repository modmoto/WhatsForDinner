using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

public sealed record StoredOffer(Offer Offer, DateTimeOffset At);

/// <summary>A price comparison a household asked for. FinishedAt null: still running.</summary>
public sealed record PriceRun(
    Guid HouseholdId, IsoWeek Week, DateTimeOffset RequestedAt, DateTimeOffset? FinishedAt,
    IReadOnlyList<Shop> FailedShops);

public interface IPriceRepository
{
    Task<IReadOnlyList<StoredOffer>> OffersAsync(IReadOnlyList<string> keys, CancellationToken ct = default);

    Task SaveOfferAsync(StoredOffer offer, CancellationToken ct = default);

    Task<PriceRun?> RunAsync(Guid householdId, IsoWeek week, CancellationToken ct = default);

    Task SaveRunAsync(PriceRun run, CancellationToken ct = default);
}
