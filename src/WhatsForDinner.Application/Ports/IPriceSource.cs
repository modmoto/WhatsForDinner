using WhatsForDinner.Domain.Prices;

namespace WhatsForDinner.Application.Ports;

/// <summary>The search of one shop, at the market the household buys at.</summary>
public interface IPriceSource
{
    Shop Shop { get; }

    Task<IReadOnlyList<ShopProduct>> SearchAsync(string term, CancellationToken ct = default);
}
