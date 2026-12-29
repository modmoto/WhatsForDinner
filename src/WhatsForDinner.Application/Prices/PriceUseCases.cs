using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Prices;

/// <summary>Run null: never asked for this week.</summary>
public sealed record PriceView(PriceRun? Run, bool IsRunning, PriceComparison Comparison);

/// <summary>Compares what is still to buy with the prices the sync stored.</summary>
public sealed class GetPriceComparison(GetShoppingList lists, LoadPantry pantry, IPriceRepository prices, IClock clock)
{
    // a run that never finished, such as one of a restarted sync, can be asked for again
    private static readonly TimeSpan GivenUpAfter = TimeSpan.FromMinutes(15);

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<PriceView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await lists.ExecuteAsync(householdId, week, ct) is not { } view) return null;
        var items = view.List.ToOrder;
        var run = await prices.RunAsync(householdId, week, ct);
        var offers = await prices.OffersAsync([.. items.Select(i => i.Key)], ct);
        var catalogue = (await pantry.ExecuteAsync(householdId, ct)).Catalogue;
        var running = run is { FinishedAt: null } && clock.Now - run.RequestedAt < GivenUpAfter;
        return new PriceView(run, running,
            PriceComparison.For(items, catalogue, [.. offers.Select(o => o.Offer)]));
    }
}

/// <summary>Has the sync process ask the shops.</summary>
public sealed class RequestPriceComparison(
    GetShoppingList lists, GetPriceComparison get, IPriceRepository prices, ISyncQueue queue, IClock clock)
{
    public async Task<PriceView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await get.ExecuteAsync(householdId, week, ct) is not { } current) return null;
        if (current.IsRunning) return current;
        var view = (await lists.ExecuteAsync(householdId, week, ct))!;
        await prices.SaveRunAsync(new PriceRun(householdId, week, clock.Now, null, []), ct);
        queue.RequestPriceSync(householdId, week, [.. view.List.ToOrder.Select(i => i.Key)]);
        return await get.ExecuteAsync(householdId, week, ct);
    }
}

/// <summary>Pause: between two requests to shops, as their rules ask.</summary>
public sealed record PriceSyncOptions(TimeSpan Pause);

public sealed class SyncPrices(
    IEnumerable<IPriceSource> sources, IPriceRepository prices, LoadPantry pantry, IClock clock,
    PriceSyncOptions options, ILogger<SyncPrices> logger)
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(24);

    public async Task ExecuteAsync(Guid householdId, IsoWeek week, IReadOnlyList<string> keys,
        CancellationToken ct = default)
    {
        var catalogue = (await pantry.ExecuteAsync(householdId, ct)).Catalogue;
        var stored = await prices.OffersAsync(keys, ct);
        List<Shop> failed = [];
        foreach (var source in sources)
        {
            var fresh = stored.Where(o => o.Offer.Shop == source.Shop && clock.Now - o.At < FreshFor)
                .Select(o => o.Offer.Key).ToHashSet();
            foreach (var key in keys.Where(k => !fresh.Contains(k)))
            {
                var ingredient = catalogue.Find(key);
                // unknown ingredients have the recipe's name in their key
                var name = ingredient?.Name ?? key[(key.IndexOf(':') + 1)..];
                IReadOnlyList<ShopProduct> found;
                try
                {
                    found = await source.SearchAsync(name, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    logger.LogWarning("{Shop} failed at '{Name}': {Problem}", source.Shop, name, e.Message);
                    failed.Add(source.Shop);
                    break;
                }

                var matching = ProductMatch.Of([name, .. ingredient?.Aliases ?? []], found, ingredient?.Aisle);
                logger.LogInformation("{Shop} '{Name}': {Matching} of {Found} products", source.Shop, name,
                    matching.Count, found.Count);
                await prices.SaveOfferAsync(new StoredOffer(new Offer(source.Shop, key, matching), clock.Now), ct);
                await Task.Delay(options.Pause, ct);
            }
        }

        if (await prices.RunAsync(householdId, week, ct) is { } run)
            await prices.SaveRunAsync(run with { FinishedAt = clock.Now, FailedShops = failed }, ct);
    }
}
