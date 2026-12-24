using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class GetUnknownIngredientsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lists_the_names_the_catalogue_lacks_the_most_used_first()
    {
        var recipes = new InMemoryRecipeRepository();
        await StoreAsync(recipes, "Moon rice", "Mint/Star herbs", "Mint");
        await StoreAsync(recipes, "Comet cheese", "Moon rice", "Moon rice");

        var result = await new GetUnknownIngredients(recipes, new Catalogue()).ExecuteAsync(Ct);

        Assert.Equal(4, result.Names);
        Assert.Equal([("Moon rice", 2), ("Comet cheese", 1), ("Mint/Star herbs", 1)],
            result.Unknown.Select(u => (u.Name, u.Recipes)));
        Assert.Equal(["Star herbs"], result.Unknown[2].MissingParts);
    }

    private static Task StoreAsync(InMemoryRecipeRepository recipes, params string[] ingredients) =>
        recipes.SaveAsync(new SyncedRecipe(Recipe.Create(new HouseholdSource(Guid.NewGuid()), new RecipeContent("Dish")
        {
            Ingredients = [.. ingredients.Select(i => new RecipeIngredient(i, new Dictionary<int, Amount>()))],
        }), null, []), Ct);

    private sealed class Catalogue : IIngredientRepository
    {
        public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(
            new IngredientCatalogue([new Ingredient("mint", "Mint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce }]));
    }
}
