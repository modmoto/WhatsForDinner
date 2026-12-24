using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class WeekPlanFlowTests
{
    private static readonly IsoWeek This = new(2026, 52);
    private static readonly IsoWeek Next = new(2026, 53);

    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryWeekMenuRepository _menus = new();
    private readonly InMemoryHouseholdRepository _households = new();
    private readonly InMemoryWeekPlanRepository _plans = new();
    private readonly Clock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GetHousehold Household => new(_households);

    private OpenWeekPlan Open => new(
        _plans, _menus, _recipes, new InMemoryIngredientRepository(), Household, _clock);

    private GetWeekPlan Get => new(Open, _plans, _recipes, _menus, _clock);

    [Fact]
    public async Task An_opened_week_is_complete_and_stored_once()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 5);

        var first = await Get.ExecuteAsync(id, This, Ct);
        var second = await Get.ExecuteAsync(id, This, Ct);

        Assert.Equal((3, 2), (first!.Dishes.Count, first.Alternatives.Count));
        Assert.Equal(Names(first), Names(second!));
        Assert.Equal(1, _plans.Saves);
    }

    [Fact]
    public async Task The_next_week_has_other_dishes_than_this_one_and_is_filled_before_its_menu_is_there()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 6);
        var current = await Get.ExecuteAsync(id, This, Ct);

        var next = await Get.ExecuteAsync(id, Next, Ct);

        Assert.False(next!.HasMenu);
        Assert.Equal(3, next.Dishes.Count);
        Assert.Empty(Names(current!).Intersect(Names(next)));
    }

    [Fact]
    public async Task A_swapped_dish_stays()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 5);
        var plan = await Get.ExecuteAsync(id, This, Ct);
        var (old, other) = (plan!.Dishes[0].Recipe.Id, plan.Alternatives[0].Recipe.Id);

        await new SwapDish(Open, _plans).ExecuteAsync(id, This, old, other, Ct);

        var changed = await Get.ExecuteAsync(id, This, Ct);
        Assert.Equal(other, changed!.Dishes[0].Recipe.Id);
        Assert.Contains(changed.Alternatives, a => a.Recipe.Id == old);
    }

    [Fact]
    public async Task A_week_that_is_over_is_only_shown_and_its_dishes_can_be_skipped()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 5);
        var dish = (await Get.ExecuteAsync(id, This, Ct))!.Dishes[0].Recipe.Id;
        _clock.Now = _clock.Now.AddDays(7);

        var skipped = await new SkipDish(Get, Open, _plans, _clock).ExecuteAsync(id, This, dish, true, Ct);

        Assert.True(skipped!.IsOver);
        Assert.True(skipped.Dishes[0].IsSkipped);
        Assert.Empty(skipped.Alternatives);
        Assert.Null(await Get.ExecuteAsync(id, new IsoWeek(2026, 40), Ct));
        Assert.Equal(DomainError.WeekOver, (await Assert.ThrowsAsync<DomainException>(
            () => new ChangeDishServings(Open, _plans).ExecuteAsync(id, This, dish, 3, Ct))).Error);
    }

    [Fact]
    public async Task Tells_which_wishes_an_alternative_fulfils()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 5);

        var plan = await Get.ExecuteAsync(id, This, Ct);

        Assert.All(plan!.Alternatives, a => Assert.Equal([DishWish.Vegetarian], a.Wishes));
        Assert.Equal(0, plan.MissingDishes);
    }

    [Fact]
    public async Task Tells_how_many_dishes_are_missing()
    {
        var id = await EnterAsync();
        await MenuAsync(This, 2);

        Assert.Equal(1, (await Get.ExecuteAsync(id, This, Ct))!.MissingDishes);
    }

    [Theory]
    [InlineData(2027, 1)]
    [InlineData(2026, 60)]
    public async Task Other_weeks_are_not_open(int year, int week)
    {
        var id = await EnterAsync();

        Assert.Equal(DomainError.WeekNotOpen, (await Assert.ThrowsAsync<DomainException>(
            () => Get.ExecuteAsync(id, new IsoWeek(year, week), Ct))).Error);
    }

    private async Task<Guid> EnterAsync() => (await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct)).Id;

    private static IEnumerable<string> Names(WeekPlanView plan) => plan.Dishes.Select(d => d.Recipe.Content.Name);

    private async Task MenuAsync(IsoWeek week, int dishes)
    {
        List<MenuEntry> entries = [];
        for (var i = 1; i <= dishes; i++)
        {
            var recipe = Recipe.Create(new HelloFreshSource($"{week} {i}"), new RecipeContent($"Dish {i}")
            {
                Ingredients = [new RecipeIngredient("Mint", new Dictionary<int, Amount>())],
                Steps = [new RecipeStep("Cook", null)],
                Picture = "p.jpg",
            });
            await _recipes.SaveAsync(new SyncedRecipe(recipe, null, []), Ct);
            entries.Add(new MenuEntry($"d{i}", $"Dish {i}", new Uri("https://example.com/"), recipe.Id, null));
        }

        await _menus.SaveAsync(new WeekMenu(week, entries), Ct);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    }
}
