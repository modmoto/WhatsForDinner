using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class SpiceRackTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Counts_the_recipes_of_a_mix_and_of_its_parts()
    {
        var (recipes, households, clock) = (new InMemoryRecipeRepository(), new InMemoryHouseholdRepository(), new Clock());
        foreach (var name in new[] { "Gewürzmischung „Hello Test“", "Salt" })
            await recipes.SaveAsync(new SyncedRecipe(Recipe.Create(new HelloFreshSource(name), new RecipeContent("Dish")
            {
                Picture = "p.jpg",
                Ingredients = [new RecipeIngredient(name, new Dictionary<int, Amount>())],
                Steps = [new RecipeStep("Cook.", null)],
            }), null, []), Ct);
        var id = (await new EnterHousehold(households).ExecuteAsync("anna", ct: Ct)).Id;
        var load = new LoadPantry(
            new InMemoryPantryRepository(), new InMemoryWeekPlanRepository(), recipes, new Catalogue(), new InMemoryHouseholdRepository(), clock);

        var rack = await new GetSpiceRack(load, new RecipeShelf(clock), recipes, households).ExecuteAsync(id, Ct);

        var mix = Assert.Single(rack.Mixes);
        Assert.Equal((1, false), (mix.Uses, mix.IsSubstitute));
        Assert.Equal([new SpicePart("salt", "Salt", false)], mix.Parts);
        var salt = Assert.Single(rack.Spices);
        Assert.Equal((2, null), (salt.Uses, salt.State));
    }

    private sealed class Catalogue : IIngredientRepository
    {
        public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(new IngredientCatalogue(
        [
            new Ingredient("salt", "Salt") { Kind = IngredientKind.Plant, Aisle = Aisle.Spices },
            new Ingredient("hello-test", "Gewürzmischung „Hello Test“")
            {
                Kind = IngredientKind.Plant, Aisle = Aisle.Spices, Mix = [new MixPart("Salt", "salt")],
            },
            new Ingredient("hello-unused", "Gewürzmischung „Hello Unused“")
            {
                Kind = IngredientKind.Plant, Aisle = Aisle.Spices, Mix = [new MixPart("Salt", "salt")],
            },
        ]));
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now => new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    }
}
