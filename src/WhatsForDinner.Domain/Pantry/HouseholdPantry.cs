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
    /// Whether there is as much of an ingredient of a recipe as it needs, of "A/B" of both; to taste or in a unit that
    /// cannot be compared, some is enough. Null: it cannot be ticked off, because the catalogue does not know it, nobody
    /// buys it or no amount is known.
    /// </summary>
    public bool? HasEnough(ScaledIngredient needed) =>
        Catalogue.Needed(needed) is { Count: > 0 } bought
        && bought.All(n => n.Ingredient.Aisle != Aisle.NotBought && (n.Amount ?? n.Ingredient.Pack) is not null)
            ? bought.All(n => Covers(Find(n.Ingredient.Id), n.Amount))
            : null;

    /// <summary>The same for one part of a mix.</summary>
    public bool HasPart(Need need) => Covers(Find(need.Ingredient.Id), need.Amount);

    public IngredientsAtHome AtHomeFor(Recipe recipe, int servings) =>
        IngredientsAtHome.Of(recipe.IngredientsFor(servings).Select(HasEnough));

    private bool Covers(Stock? stock, Amount? needed)
    {
        if (stock is null) return false;
        var rest = stock.RestBefore(OpenWeeks[0]);
        return rest > 0 && (needed is null || !(stock.Ingredient.In(stock.Item.Unit, needed) > rest));
    }
}
