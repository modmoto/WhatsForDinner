using System.Text.Json;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Rewe;

/// <summary>
/// Sends the list as one recipe to the address REWE's own recipe pages use. REWE answers with a page that proposes a
/// product per ingredient.
/// </summary>
public sealed class ReweBasket : IBasketHandover
{
    // one serving in the address and in the recipe, so REWE takes the amounts as they are
    private static readonly Uri Mapping = new("https://www.rewe.de/api/recipes/mapping?servings=1");

    public BasketForm FormFor(IsoWeek week, IReadOnlyList<ShoppingItem> items) =>
        new(Mapping, "data", JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Recipe",
            ["name"] = $"Einkauf KW {week.Week}",
            ["recipeYield"] = "1",
            ["recipeIngredient"] = items.SelectMany(ReweWording.LinesFor),
        }));
}
