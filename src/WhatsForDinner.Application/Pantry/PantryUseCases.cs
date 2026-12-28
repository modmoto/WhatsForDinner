using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Pantry;

/// <summary>Rest null: nothing left. Planned: what the dishes of the open weeks need, null if nothing.</summary>
public sealed record PantryEntry(
    Ingredient Ingredient, Amount? Rest, bool IsEstimate, PantryState State, Amount? Planned);

/// <summary>By name.</summary>
public sealed class GetPantry(LoadPantry load)
{
    public async Task<IReadOnlyList<PantryEntry>> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var pantry = await load.ExecuteAsync(householdId, ct);
        return
        [
            .. pantry.Stocks.Select(s => ToEntry(s, pantry.OpenWeeks))
                .OrderBy(e => e.Ingredient.Name, StringComparer.InvariantCultureIgnoreCase),
        ];
    }

    private static PantryEntry ToEntry(Stock stock, IReadOnlyList<IsoWeek> weeks)
    {
        var isEstimate = stock.IsEstimateIn(weeks[0]);
        return new PantryEntry(stock.Ingredient, stock.Readable(stock.RestBefore(weeks[0]), isEstimate), isEstimate,
            stock.StateIn(weeks), stock.Readable(weeks.Sum(stock.NeededIn), isEstimate: true));
    }
}

/// <summary>What the household says about one ingredient. Of a HelloFresh product it is the one bought instead.</summary>
public sealed class ChangePantry(LoadPantry load, IPantryRepository items, IClock clock)
{
    public Task CountAsync(Guid householdId, string ingredientId, Amount amount, CancellationToken ct = default) =>
        ChangeAsync(householdId, ingredientId, amount.Unit,
            (_, stock) => stock.Item.Count(amount, stock.Ingredient, clock.Now), ct);

    /// <summary>There is still enough for what is planned.</summary>
    public Task ConfirmAsync(Guid householdId, string ingredientId, CancellationToken ct = default) =>
        ChangeAsync(householdId, ingredientId, Unit.Gram, (pantry, stock) =>
        {
            if (stock.Item.IsUnknown) throw new DomainException(DomainError.NotInPantry);
            stock.Item.Confirm(stock.EnoughFor(pantry.OpenWeeks), clock.Now);
        }, ct);

    public Task MarkEmptyAsync(Guid householdId, string ingredientId, CancellationToken ct = default) =>
        ChangeAsync(householdId, ingredientId, Unit.Gram,
            (_, stock) => stock.Item.MarkEmpty(stock.Ingredient, clock.Now), ct);

    /// <summary>As if it had never been there.</summary>
    public Task RemoveAsync(Guid householdId, string ingredientId, CancellationToken ct = default) =>
        items.RemoveAsync(householdId, ingredientId, ct);

    private async Task ChangeAsync(Guid householdId, string ingredientId, Unit unit,
        Action<HouseholdPantry, Stock> change, CancellationToken ct)
    {
        var pantry = await load.ExecuteAsync(householdId, ct);
        var ingredient = pantry.Catalogue.Find(ingredientId) ?? throw new DomainException(DomainError.IngredientUnknown);
        var stock = pantry.StockOf(pantry.Catalogue.ToBuy(ingredient), unit);
        change(pantry, stock);
        await items.KeepAsync(stock.Item, ct);
    }
}

/// <summary>Says for an ingredient of a recipe whether there is enough of it at home for that dish.</summary>
public sealed class TickRecipeIngredient(
    LoadPantry load, IPantryRepository items, IRecipeRepository recipes, IClock clock)
{
    /// <summary>
    /// Per ingredient of the recipe and per serving choice, see <see cref="HouseholdPantry.HasEnough"/>. Null: there is
    /// no such recipe for this household.
    /// </summary>
    public async Task<IReadOnlyList<IReadOnlyList<bool?>>?> ExecuteAsync(Guid householdId, Guid recipeId, string name,
        int servings, bool isAtHome, IReadOnlyList<int> choices, string? partId = null, CancellationToken ct = default)
    {
        if ((await recipes.FindAsync(recipeId, ct))?.Recipe is not { } recipe || !recipe.IsVisibleTo(householdId))
            return null;
        if (choices.Append(servings).Any(s => s is < 1 or > HouseholdSettings.MaxServings))
            throw new DomainException(DomainError.ServingsOutOfRange);

        var needed = recipe.IngredientsFor(servings);
        var pantry = await load.ExecuteAsync(householdId, ct);
        var ticked = needed.FirstOrDefault(n => n.Name == name);
        if (ticked is null || pantry.HasEnough(ticked) is null) throw new DomainException(DomainError.IngredientUnknown);
        var bought = pantry.Catalogue.Needed(ticked)!.Where(n => partId is null || n.Ingredient.Id == partId).ToList();
        if (bought.Count == 0) throw new DomainException(DomainError.IngredientUnknown);
        foreach (var (ingredient, amount) in bought)
        {
            var stock = pantry.StockOf(ingredient, amount?.Converted.Unit ?? Unit.Gram);
            if (isAtHome) stock.Item.Confirm(
                stock.AtHome(pantry.OpenWeeks[0], stock.EnoughFor(pantry.OpenWeeks, amount)), clock.Now);
            else stock.Item.MarkEmpty(ingredient, clock.Now);
            await items.KeepAsync(stock.Item, ct);
        }

        var changed = await load.ExecuteAsync(householdId, ct);
        var scaled = choices.Select(recipe.Content.Scaled).ToArray();
        return
        [
            .. recipe.Content.Ingredients.Select((_, i) => (IReadOnlyList<bool?>)
                [.. scaled.Select(s => s[i] is { } used ? changed.HasEnough(used) : null)]),
        ];
    }
}
