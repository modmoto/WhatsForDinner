using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class BrowseRecipesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryWeekMenuRepository _menus = new();
    private readonly InMemoryHouseholdRepository _households = new();

    private LoadPantry Load => new(new InMemoryPantryRepository(), new InMemoryWeekPlanRepository(), _recipes,
        new InMemoryIngredientRepository(), new Clock());

    [Fact]
    public async Task Lists_this_weeks_recipes_in_menu_order_each_once()
    {
        var (soup, pie) = (await StoredAsync("Moon soup"), await StoredAsync("Star pie"));
        await MenuAsync(new IsoWeek(2026, 52), pie.Id, null, soup.Id, pie.Id);
        await MenuAsync(new IsoWeek(2026, 53), soup.Id);

        var week = await WeekAsync();

        Assert.Equal(new IsoWeek(2026, 52), week.Week);
        Assert.Equal(["Star pie", "Moon soup"], week.Recipes.Select(r => r.Content.Name));
        Assert.Equal(0, week.Hidden);
    }

    [Fact]
    public async Task Hides_what_the_diet_profile_does_not_allow_and_says_how_many()
    {
        var (soup, pie) = (await StoredAsync("Moon soup"), await StoredAsync("Star pie", diet: Diet.Vegan));
        await MenuAsync(new IsoWeek(2026, 52), pie.Id, null, soup.Id, pie.Id);
        var household = await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);
        household.Change(new DietProfile(Diet.Vegan, [], false, []));
        await _households.SaveAsync(household, Ct);

        var week = await WeekAsync();

        Assert.Equal(["Star pie"], week.Recipes.Select(r => r.Content.Name));
        Assert.Equal(1, week.Hidden);
    }

    [Fact]
    public async Task A_week_without_a_menu_is_empty() =>
        Assert.Empty((await WeekAsync()).Recipes);

    [Fact]
    public async Task Scales_the_ingredients_for_each_serving_choice_starting_at_the_households_default()
    {
        var household = await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);
        var get = new GetHousehold(_households);
        await new ChangeHouseholdSettings(_households, get).ExecuteAsync(household.Id, 3, 6, null, ct: Ct);
        var soup = await StoredAsync("Moon soup");

        var view = await new GetRecipe(_recipes, Load, get).ExecuteAsync(household.Id, soup.Id, ct: Ct);

        Assert.Equal(6, view!.Servings);
        Assert.Equal([2, 3, 4, 6], view.ServingChoices);
        Assert.Equal([100m, 150m, 200m, 300m], view.Ingredients[0].Amounts.Select(a => a!.Value));
    }

    [Theory]
    [InlineData(6, 6)]
    [InlineData(20, 2)]
    public async Task Starts_at_the_servings_asked_for_if_they_are_possible(int wanted, int servings)
    {
        var household = await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);
        var soup = await StoredAsync("Moon soup");

        var view = await new GetRecipe(_recipes, Load, new GetHousehold(_households))
            .ExecuteAsync(household.Id, soup.Id, wanted, Ct);

        Assert.Equal(servings, view!.Servings);
    }

    [Fact]
    public async Task Another_households_recipe_does_not_exist()
    {
        var household = await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);
        var secret = await StoredAsync("Secret stew", new HouseholdSource(Guid.NewGuid()));
        var get = new GetRecipe(_recipes, Load, new GetHousehold(_households));

        Assert.Null(await get.ExecuteAsync(household.Id, secret.Id, ct: Ct));
        Assert.Null(await get.ExecuteAsync(household.Id, Guid.NewGuid(), ct: Ct));
    }

    private async Task<WeekRecipes> WeekAsync()
    {
        var household = await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct);
        return await new GetWeekRecipes(_menus, _recipes, new InMemoryIngredientRepository(),
            new GetHousehold(_households), new Clock()).ExecuteAsync(household.Id, Ct);
    }

    private async Task<Recipe> StoredAsync(string name, RecipeSource? source = null, Diet? diet = null)
    {
        var recipe = Recipe.Create(source ?? new HelloFreshSource(name), new RecipeContent(name)
        {
            Diet = diet,
            Ingredients = [new RecipeIngredient("Moon rice", new Dictionary<int, Amount> { [2] = new(100, Unit.Gram) })],
        });
        await _recipes.SaveAsync(new SyncedRecipe(recipe, null, []), Ct);
        return recipe;
    }

    private Task MenuAsync(IsoWeek week, params Guid?[] recipes) => _menus.SaveAsync(new WeekMenu(week,
        [.. recipes.Select((id, i) => new MenuEntry($"d{i}", $"Dish {i}", new Uri("https://example.com/"), id, null))]),
        Ct);

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now => new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    }
}
