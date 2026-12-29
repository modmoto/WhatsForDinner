using Microsoft.Extensions.Logging;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Prices;

/// <summary>UpdatedAt: of the oldest price used; null: there is none.</summary>
public sealed record PriceView(DateTimeOffset? UpdatedAt, PriceComparison Comparison);

/// <summary>Compares what is still to buy with the prices the sync stored. Never asks a shop.</summary>
public sealed class GetPriceComparison(GetShoppingList lists, LoadPantry pantry, IPriceRepository prices, IClock clock)
{
    // a price the sync could not renew for this long says nothing any more
    private static readonly TimeSpan UsedFor = TimeSpan.FromDays(7);

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<PriceView?> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        if (await lists.ExecuteAsync(householdId, week, ct) is not { } view) return null;
        var items = view.List.ToOrder;
        List<StoredOffer> offers =
        [
            .. (await prices.OffersAsync([.. items.Select(i => i.Key)], ct)).Where(o => clock.Now - o.At < UsedFor),
        ];
        var catalogue = (await pantry.ExecuteAsync(householdId, ct)).Catalogue;
        return new PriceView(offers.Count > 0 ? offers.Min(o => o.At) : null,
            PriceComparison.For(items, catalogue, [.. offers.Select(o => o.Offer)]));
    }
}

/// <summary>Pause: between two requests to shops, as their rules ask.</summary>
public sealed record PriceSyncOptions(TimeSpan Pause);

/// <summary>Keeps a copy of every shop's price for every ingredient of the catalogue, renewed daily.</summary>
public sealed class SyncPrices(
    IEnumerable<IPriceSource> sources, IPriceRepository prices, IIngredientRepository ingredients, IClock clock,
    PriceSyncOptions options, ILogger<SyncPrices> logger)
{
    // below a day, so the daily run renews all; a run after a restart goes on where the last one ended
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(20);

    /// <summary>Returns what went wrong, null if every shop answered.</summary>
    public async Task<string?> ExecuteAsync(CancellationToken ct = default)
    {
        List<Ingredient> sold = [.. (await ingredients.LoadAsync(ct)).All.Where(i => i.IsSold)];
        var stored = await prices.OffersAsync([.. sold.Select(i => i.Id)], ct);
        List<string> problems = [];
        foreach (var source in sources)
        {
            var fresh = stored.Where(o => o.Offer.Shop == source.Shop && clock.Now - o.At < FreshFor)
                .Select(o => o.Offer.Key).ToHashSet();
            foreach (var ingredient in sold.Where(i => !fresh.Contains(i.Id)))
            {
                IReadOnlyList<ShopProduct> found;
                try
                {
                    found = await source.SearchAsync(ingredient.Name, ct);
                }
                catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    problems.Add($"{source.Shop} failed at '{ingredient.Name}': {e.Message}");
                    break;
                }

                var matching = ProductMatch.Of([ingredient.Name, .. ingredient.Aliases], found, ingredient.Aisle);
                logger.LogInformation("{Shop} '{Name}': {Matching} of {Found} products", source.Shop, ingredient.Name,
                    matching.Count, found.Count);
                await prices.SaveOfferAsync(
                    new StoredOffer(new Offer(source.Shop, ingredient.Id, matching), clock.Now), ct);
                await Task.Delay(options.Pause, ct);
            }
        }

        return problems.Count > 0 ? string.Join(" ", problems) : null;
    }
}
