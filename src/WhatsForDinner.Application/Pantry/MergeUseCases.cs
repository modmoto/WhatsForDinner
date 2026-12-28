using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Pantry;

public sealed record Merge(Ingredient Source, Ingredient Target);

/// <summary>What buying the target instead of the source adds.</summary>
public sealed record MergeWarning(IReadOnlyList<Allergen> Allergens, Diet? LostDiet);

public sealed class GetMerges(IHouseholdRepository households, IIngredientRepository ingredients)
{
    public async Task<IReadOnlyList<Merge>> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var catalogue = await ingredients.LoadAsync(ct);
        return
        [
            .. (await households.FindAsync(householdId, ct))!.Merges
                .Select(m => (Source: catalogue.Find(m.Key), Target: catalogue.Find(m.Value)))
                .Where(m => m is { Source: not null, Target: not null })
                .Select(m => new Merge(m.Source!, m.Target!))
                .OrderBy(m => m.Source.Name, StringComparer.InvariantCultureIgnoreCase),
        ];
    }
}

public sealed class PreviewMerge(IIngredientRepository ingredients)
{
    public async Task<MergeWarning> ExecuteAsync(string sourceId, string targetId, CancellationToken ct = default)
    {
        var (source, target) = (await ingredients.LoadAsync(ct)).Mergeable(sourceId, targetId);
        return new MergeWarning(target.AllergensBeyond(source), target.DietLostAgainst(source));
    }
}

public sealed class MergeIngredients(
    LoadPantry load, IPantryRepository items, IHouseholdRepository households, IIngredientRepository ingredients,
    IClock clock)
{
    /// <summary>What is at home of the source counts as the target from now on.</summary>
    public async Task ExecuteAsync(Guid householdId, string sourceId, string targetId, CancellationToken ct = default)
    {
        var catalogue = await ingredients.LoadAsync(ct);
        catalogue.Mergeable(sourceId, targetId);
        var pantry = await load.ExecuteAsync(householdId, ct);
        var household = (await households.FindAsync(householdId, ct))!;
        var target = catalogue.Find(household.Merge(sourceId, targetId))!;

        var now = pantry.OpenWeeks[0];
        if (pantry.Find(sourceId) is { } source && source.RestBefore(now) is > 0 and var rest)
        {
            var stock = pantry.StockOf(target, source.Item.Unit);
            // what does not convert stays stored and is back after splitting
            if (target.In(stock.Item.Unit, new Amount(rest, source.Item.Unit)) is { } added)
            {
                stock.Item.Confirm(stock.RestBefore(now) + added, clock.Now);
                await items.KeepAsync(stock.Item, ct);
                await items.RemoveAsync(householdId, sourceId, ct);
            }
        }

        await households.SaveAsync(household, ct);
    }
}

public sealed class SplitIngredient(IHouseholdRepository households)
{
    public async Task ExecuteAsync(Guid householdId, string sourceId, CancellationToken ct = default)
    {
        var household = (await households.FindAsync(householdId, ct))!;
        household.Split(sourceId);
        await households.SaveAsync(household, ct);
    }
}

internal static class Merging
{
    public static (Ingredient Source, Ingredient Target) Mergeable(
        this IngredientCatalogue catalogue, string sourceId, string targetId)
    {
        var source = catalogue.Find(sourceId) ?? throw new DomainException(DomainError.IngredientUnknown);
        var target = catalogue.Find(targetId) ?? throw new DomainException(DomainError.IngredientUnknown);
        if (source.Id == target.Id || !source.IsSold || !target.IsSold)
            throw new DomainException(DomainError.MergeNotPossible);
        return (source, target);
    }
}
