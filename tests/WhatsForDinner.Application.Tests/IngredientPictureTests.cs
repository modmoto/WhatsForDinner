using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class IngredientPictureTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Names_of_one_ingredient_keep_their_own_pictures()
    {
        var recipes = new InMemoryRecipeRepository();
        await StoreAsync(recipes, ("Mint", "mint.png"));
        await StoreAsync(recipes, ("Minze", "other.png"));
        await StoreAsync(recipes, ("Minze", "other.png"));
        var pictures = new GetIngredientPictures(
            new RecipeShelf(new Clock()), recipes, new Catalogue(), new IngredientPictureCache());

        var files = await pictures.ExecuteAsync(Ct);

        Assert.Equal("mint.png", files.ByName["mint"]);
        Assert.Equal("other.png", files.ByName["Minze"]);
        // the own name counts before the more frequent alias
        Assert.Equal("mint.png", files.ById["mint"]);
    }

    private static Task StoreAsync(InMemoryRecipeRepository recipes, (string Name, string Picture) ingredient) =>
        recipes.SaveAsync(new SyncedRecipe(Recipe.Create(new HelloFreshSource(Guid.NewGuid().ToString()), new RecipeContent("Dish")
        {
            Picture = "dish.jpg",
            Ingredients = [new RecipeIngredient(ingredient.Name, new Dictionary<int, Amount>(), ingredient.Picture)],
            Steps = [new RecipeStep("Cook.", null)],
        }), null, []), Ct);

    private sealed class Catalogue : IIngredientRepository
    {
        public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(new IngredientCatalogue(
        [
            new Ingredient("mint", "Mint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce, Aliases = ["Minze"] },
        ]));
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
