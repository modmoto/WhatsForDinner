using Microsoft.Extensions.Logging.Abstractions;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Prices;
using WhatsForDinner.Domain.Prices;

namespace WhatsForDinner.Application.Tests;

public sealed class SyncPricesTests
{
    private sealed class Shelf : IPriceRepository
    {
        public Dictionary<(Shop, string), StoredOffer> Kept { get; } = [];

        public Task<IReadOnlyList<StoredOffer>> OffersAsync(IReadOnlyList<string> keys, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<StoredOffer>>([.. Kept.Values.Where(o => keys.Contains(o.Offer.Key))]);

        public Task SaveOfferAsync(StoredOffer offer, CancellationToken ct = default)
        {
            Kept[(offer.Offer.Shop, offer.Offer.Key)] = offer;
            return Task.CompletedTask;
        }
    }

    private sealed class Store(bool answers) : IPriceSource
    {
        public int Asked { get; private set; }

        public Shop Shop => Shop.Edeka;

        public Task<IReadOnlyList<ShopProduct>> SearchAsync(string term, CancellationToken ct = default)
        {
            Asked++;
            return answers
                ? Task.FromResult<IReadOnlyList<ShopProduct>>([ShopProduct.Of(term, 1)])
                : throw new HttpRequestException("no");
        }
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 30, 3, 0, 0, TimeSpan.Zero);
    }

    private readonly Shelf _shelf = new();
    private readonly Clock _clock = new();

    private Task<string?> RunAsync(Store store) => new SyncPrices([store], _shelf, new InMemoryIngredientRepository(),
        _clock, new PriceSyncOptions(TimeSpan.Zero), NullLogger<SyncPrices>.Instance).ExecuteAsync();

    [Fact]
    public async Task AsksForEveryIngredientOnceADay()
    {
        var store = new Store(answers: true);

        Assert.Null(await RunAsync(store));
        await RunAsync(store);
        Assert.Equal(4, store.Asked);

        _clock.Now += TimeSpan.FromDays(1);
        await RunAsync(store);
        Assert.Equal(8, store.Asked);
    }

    [Fact]
    public async Task LeavesAShopAloneThatDoesNotAnswer()
    {
        var store = new Store(answers: false);

        Assert.NotNull(await RunAsync(store));
        Assert.Equal(1, store.Asked);
        Assert.Empty(_shelf.Kept);
    }
}
