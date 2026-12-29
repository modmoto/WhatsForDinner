using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Pantry;

public sealed class GetBasics(LoadPantry load, IHouseholdRepository households)
{
    public async Task<IReadOnlyList<Basic>> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var unwanted = (await households.FindAsync(householdId, ct))!.UnwantedBasics;
        return Basic.Of(await load.ExecuteAsync(householdId, ct), unwanted);
    }

    /// <summary>A pack of each basic that is wanted and not at home.</summary>
    public static IReadOnlyList<ShoppingItem> ToBuy(IEnumerable<Basic> basics) =>
    [
        .. basics.Where(b => b.IsToBuy).Select(b => new ShoppingItem(b.Ingredient.Id, b.Ingredient.Name,
            b.Ingredient.Aisle, b.Ingredient.IsStaple, [b.Ingredient.Pack!], IsUsedToTaste: false,
            IsStockUp: true)),
    ];
}

public sealed class ChangeBasics(
    LoadPantry load, IPantryRepository items, IHouseholdRepository households, IIngredientRepository ingredients,
    IClock clock)
{
    public async Task KeepAsync(Guid householdId, string ingredientId, bool isWanted, CancellationToken ct = default)
    {
        var household = (await households.FindAsync(householdId, ct))!;
        var ingredient = (await ingredients.LoadAsync(ct)).Merging(household.Merges).Find(ingredientId)
                         ?? throw new DomainException(DomainError.IngredientUnknown);
        household.KeepBasic(ingredient, isWanted);
        await households.SaveAsync(household, ct);
    }

    /// <summary>It was bought or is there anyway: a full pack, or enough for the plan if some was left.</summary>
    public async Task HaveAsync(Guid householdId, string ingredientId, CancellationToken ct = default)
    {
        var pantry = await load.ExecuteAsync(householdId, ct);
        var basic = await FindAsync(pantry, ingredientId);
        var stock = pantry.StockOf(basic, basic.Pack!.Unit);
        stock.Item.Confirm(stock.AtHome(pantry.OpenWeeks[0], stock.EnoughFor(pantry.OpenWeeks)), clock.Now);
        await items.KeepAsync(stock.Item, ct);
    }

    private static Task<Ingredient> FindAsync(HouseholdPantry pantry, string ingredientId) =>
        pantry.Catalogue.Find(ingredientId) is { IsBasic: true } basic
            ? Task.FromResult(basic)
            : throw new DomainException(DomainError.IngredientUnknown);
}
