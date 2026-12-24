using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Pantry;

/// <summary>
/// The pantry of a household with what its dishes used and will use. OpenWeeks: those that can be planned, this one
/// first. Stocks: one per item.
/// </summary>
public sealed record HouseholdPantry(
    Guid HouseholdId, IReadOnlyList<IsoWeek> OpenWeeks, IngredientCatalogue Catalogue, IReadOnlyList<Stock> Stocks,
    IReadOnlyList<DishNeed> Needs)
{
    public Stock? Find(string ingredientId) => Stocks.FirstOrDefault(s => s.Ingredient.Id == ingredientId);

    /// <summary>For an ingredient not in the pantry yet it is one nothing is known about.</summary>
    public Stock StockOf(Ingredient ingredient, Unit unit) => Find(ingredient.Id)
        ?? new Stock(PantryItem.New(HouseholdId, ingredient, unit), ingredient, Needs);

    /// <summary>
    /// Whether some of an ingredient of a recipe is there, of "A/B" of both. Null: it cannot be ticked off, because the
    /// catalogue does not know it, nobody buys it or no amount is known.
    /// </summary>
    public bool? HasSome(ScaledIngredient needed) =>
        Catalogue.ToBuy(needed.Name) is { Count: > 0 } bought
        && bought.All(i => i.Aisle != Aisle.NotBought && (needed.Amount ?? i.Pack) is not null)
            ? bought.All(i => Find(i.Id)?.RestBefore(OpenWeeks[0]) > 0)
            : null;

    // which ingredients count does not depend on the servings
    public IngredientsAtHome AtHomeFor(Recipe recipe) => IngredientsAtHome.Of(recipe.IngredientsFor(1).Select(HasSome));
}
