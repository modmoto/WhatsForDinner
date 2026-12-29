using WhatsForDinner.Domain.Prices;

namespace WhatsForDinner.Application.Ports;

public sealed record StoredOffer(Offer Offer, DateTimeOffset At);

public interface IPriceRepository
{
    Task<IReadOnlyList<StoredOffer>> OffersAsync(IReadOnlyList<string> keys, CancellationToken ct = default);

    Task SaveOfferAsync(StoredOffer offer, CancellationToken ct = default);
}
