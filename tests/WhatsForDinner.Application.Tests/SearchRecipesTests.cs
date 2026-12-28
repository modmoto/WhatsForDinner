using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class SearchRecipesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryHouseholdRepository _households = new();
    private readonly SyncWeekMenusTests.FakeClock _clock = new() { Now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero) };
    private readonly InMemoryRecipeRecordRepository _records = new();
    private readonly RecipeShelf _shelf;

    public SearchRecipesTests() => _shelf = new RecipeShelf(_clock);

    private SearchRecipes Search =>
        new(_shelf, _recipes, new InMemoryIngredientRepository(), new GetHousehold(_households),
            new LoadPantry(new InMemoryPantryRepository(), new InMemoryWeekPlanRepository(), _recipes,
                new InMemoryIngredientRepository(), _households, _clock), _records);

    private async Task<Household> HouseholdAsync() => await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);

    private async Task<FoundRecipes> FindAsync(
        string? category = null, string? cuisine = null, string? text = null, int page = 1) =>
        await Search.ExecuteAsync((await HouseholdAsync()).Id, new RecipeSearch(category, cuisine, text), page, ct: Ct);

    [Fact]
    public async Task Finds_all_words_in_name_headline_or_ingredients_names_first()
    {
        await StoredAsync("Apple pie", ingredient: "Moon rice");
        await StoredAsync("Moon rice bowl");
        await StoredAsync("Star soup", headline: "with rice from the moon");
        await StoredAsync("Plain soup", ingredient: "Water");

        var found = await FindAsync(text: "MOON rice");

        Assert.Equal(["Moon rice bowl", "Apple pie", "Star soup"], found.Recipes.Select(r => r.Content.Name));
    }

    [Fact]
    public async Task Narrows_by_category_and_cuisine_and_lists_a_name_once()
    {
        await StoredAsync("Moon soup", categories: ["Suppe", "Neu"], cuisines: ["Thai"]);
        await StoredAsync("Moon soup", categories: ["Suppe"], cuisines: ["Thai"]);
        await StoredAsync("Star pie", categories: ["Kuchen"]);

        Assert.Equal(["Moon soup"], (await FindAsync(category: "Suppe", cuisine: "Thai")).Recipes.Select(r => r.Content.Name));
        var all = await Search.CategoriesAsync((await HouseholdAsync()).Id, Ct);
        Assert.Equal([new CategoryCount("Kuchen", 1), new CategoryCount("Suppe", 1)], all.Categories);
        Assert.Equal([new CategoryCount("Thai", 1)], all.Cuisines);
    }

    [Fact]
    public async Task Gives_pages()
    {
        for (var i = 0; i < SearchRecipes.PageSize + 1; i++) await StoredAsync($"Soup {i:00}");

        var (first, second) = (await FindAsync(), await FindAsync(page: 2));

        Assert.Equal((SearchRecipes.PageSize, 25, true), (first.Recipes.Count, first.Total, first.HasMore));
        Assert.Equal(("Soup 24", false), (Assert.Single(second.Recipes).Content.Name, second.HasMore));
        Assert.Empty((await FindAsync(page: int.MaxValue)).Recipes);
    }

    [Fact]
    public async Task Applies_the_diet_profile_and_shows_only_the_own_households_recipes()
    {
        var household = await HouseholdAsync();
        await StoredAsync("Moon soup", diet: Diet.Vegan);
        await StoredAsync("Star pie");
        await StoredAsync("Our stew", source: new HouseholdSource(household.Id), diet: Diet.Vegan);
        await StoredAsync("Their stew", source: new HouseholdSource(Guid.NewGuid()), diet: Diet.Vegan);
        household.Change(new DietProfile(Diet.Vegan, [], false, []));
        await _households.SaveAsync(household, Ct);

        var found = await FindAsync();

        Assert.Equal(["Moon soup", "Our stew"], found.Recipes.Select(r => r.Content.Name));
        Assert.Equal(1, found.Hidden);
    }

    [Fact]
    public async Task Narrows_to_recipes_with_all_chosen_ingredients()
    {
        await StoredAsync("Moon soup", ingredient: "Mint");
        await StoredAsync("Star pie", ingredient: "Mint/Rice");
        await StoredAsync("Plain soup");
        var household = (await HouseholdAsync()).Id;

        async Task<IEnumerable<string>> NamesAsync(string ingredients) => (await Search.ExecuteAsync(
                household, new RecipeSearch(null, null, null, ingredients), ct: Ct))
            .Recipes.Select(r => r.Content.Name);

        Assert.Equal(["Moon soup", "Star pie"], await NamesAsync("mint"));
        Assert.Equal(["Star pie"], await NamesAsync("mint,rice"));
    }

    [Fact]
    public async Task Keeps_the_sources_recipes_for_a_while()
    {
        await StoredAsync("Moon soup");
        await FindAsync();
        await StoredAsync("Star pie");

        Assert.Equal(1, (await FindAsync()).Total);
        _clock.Now += RecipeShelf.KeptFor;
        Assert.Equal(2, (await FindAsync()).Total);
    }

    [Fact]
    public async Task Shows_one_version_of_a_dish_the_rated_one_else_the_newest()
    {
        await StoredAsync("Moon soup", headline: "old", source: new HelloFreshSource("a"));
        await StoredAsync("Doppelt Moon soup", headline: "double", source: new HelloFreshSource("b"));
        await StoredAsync("Moon soup", ingredient: "Water", headline: "other dish", source: new HelloFreshSource("c"));

        Assert.Equal(["double", "other dish"], (await FindAsync()).Recipes.Select(r => r.Content.Headline).Order());

        var rated = _recipes.All.Single(r => r.Recipe.Content.Headline == "old").Recipe.Id;
        await _records.SaveAsync(new RecipeRecord((await HouseholdAsync()).Id, rated) { Rating = 5 }, Ct);

        Assert.Equal(["old", "other dish"], (await FindAsync()).Recipes.Select(r => r.Content.Headline).Order());
    }

    private async Task StoredAsync(string name, string ingredient = "Salt", string? headline = null,
        string[]? categories = null, string[]? cuisines = null, Diet? diet = null, RecipeSource? source = null) =>
        await _recipes.SaveAsync(new SyncedRecipe(Recipe.Create(
            source ?? new HelloFreshSource(Guid.NewGuid().ToString()), new RecipeContent(name)
            {
                Headline = headline,
                Picture = "p.jpg",
                Diet = diet,
                Categories = categories ?? [],
                Cuisines = cuisines ?? [],
                Ingredients = [new RecipeIngredient(ingredient, new Dictionary<int, Amount>())],
                Steps = [new RecipeStep("Cook", null)],
            }), null, []), Ct);
}
