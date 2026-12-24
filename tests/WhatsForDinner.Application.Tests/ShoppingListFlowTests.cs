using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Tests;

public class ShoppingListFlowTests
{
    private static readonly IsoWeek This = new(2026, 52);

    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryWeekMenuRepository _menus = new();
    private readonly InMemoryHouseholdRepository _households = new();
    private readonly InMemoryWeekPlanRepository _plans = new();
    private readonly InMemoryShoppingTickRepository _ticks = new();
    private readonly InMemorySentNoteLineRepository _sent = new();
    private readonly InMemoryPantryRepository _pantry = new();
    private readonly Clock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private OpenWeekPlan Open => new(
        _plans, _menus, _recipes, new InMemoryIngredientRepository(), new InMemoryRecipeRecordRepository(),
        new GetHousehold(_households), Load, _clock);

    private LoadPantry Load => new(_pantry, _plans, _recipes, new InMemoryIngredientRepository(), _clock);

    private GetWeekPlan Plan => new(Open, _plans, _recipes, _menus, _clock);

    private GetShoppingList Get => new(Plan, Load, _ticks, _sent);

    private MarkSentToNote Send => new(Get, _sent, _plans);

    private TickShoppingItem Tick => new(Get, _ticks, _plans, Load, _pantry, _clock);

    [Fact]
    public async Task Follows_the_servings_and_leaves_out_skipped_dishes()
    {
        var id = await EnterAsync();
        Assert.Equal(60, await MintAsync(id)); // three dishes for 2 with 10 g per serving
        var dishes = (await Plan.ExecuteAsync(id, This, Ct))!.Dishes;

        await new ChangeDishServings(Open, _plans).ExecuteAsync(id, This, dishes[0].Recipe.Id, 4, Ct);
        Assert.Equal(80, await MintAsync(id));

        await new SkipDish(Plan, Open, _plans, _clock).ExecuteAsync(id, This, dishes[1].Recipe.Id, true, Ct);
        Assert.Equal(60, await MintAsync(id));
    }

    [Fact]
    public async Task A_tick_is_kept_for_the_household_until_it_is_taken_back()
    {
        var id = await EnterAsync();

        var ticked = await Tick.ExecuteAsync(id, This, "mint", TickState.HaveIt, Ct);
        Assert.Equal(TickState.HaveIt, ticked!.List.Items[0].Tick);
        Assert.Equal(TickState.HaveIt, (await Get.ExecuteAsync(id, This, Ct))!.List.Items[0].Tick);
        Assert.Empty(await _ticks.ListAsync(Guid.NewGuid(), This, Ct));

        var opened = await Tick.ExecuteAsync(id, This, "mint", null, Ct);
        Assert.Null(opened!.List.Items[0].Tick);
        Assert.Null((await Get.ExecuteAsync(id, This, Ct))!.List.Items[0].Tick);
    }

    [Fact]
    public async Task A_past_week_keeps_its_list_and_one_never_planned_has_none()
    {
        var id = await EnterAsync();
        await MintAsync(id);
        _clock.Now = _clock.Now.AddDays(7);

        Assert.True((await Get.ExecuteAsync(id, This, Ct))!.IsOver);
        Assert.Equal(60, await MintAsync(id));
        Assert.Null(await Get.ExecuteAsync(id, new IsoWeek(2026, 40), Ct));
        Assert.Null(await Tick.ExecuteAsync(id, new IsoWeek(2026, 40), "mint", TickState.Bought, Ct));
    }

    [Fact]
    public async Task After_the_first_bought_item_a_new_menu_swaps_no_dish()
    {
        var id = await EnterAsync();
        var before = await DishesAsync(id);

        await Tick.ExecuteAsync(id, This, "mint", TickState.HaveIt, Ct);
        await NewMenuAsync();
        var swapped = await DishesAsync(id);
        Assert.NotEqual(before, swapped);

        await Tick.ExecuteAsync(id, This, "mint", TickState.Bought, Ct);
        await NewMenuAsync();

        Assert.Equal(swapped, await DishesAsync(id));
    }

    [Fact]
    public async Task The_note_gets_only_what_it_does_not_hold_and_the_dishes_stay()
    {
        var id = await EnterAsync();
        var first = (await Get.ExecuteAsync(id, This, Ct))!;
        Assert.False(Assert.Single(first.NotInNote).IsMore);

        var sent = await Send.ExecuteAsync(id, This, AllOf(first), Ct);
        Assert.Empty(sent!.NotInNote);
        var dishes = await DishesAsync(id);
        await NewMenuAsync();
        Assert.Equal(dishes, await DishesAsync(id));

        await new ChangeDishServings(Open, _plans).ExecuteAsync(id, This, dishes[0], 4, Ct);
        var more = Assert.Single((await Get.ExecuteAsync(id, This, Ct))!.NotInNote);
        Assert.True(more.IsMore);
        Assert.Equal(20, Assert.Single(more.Item.Amounts).Value);
    }

    [Fact]
    public async Task Sending_to_the_shop_ticks_nothing_but_the_dishes_stay()
    {
        var id = await EnterAsync();
        var dishes = await DishesAsync(id);
        var basket = new HandOverToBasket(new Shop(), Get, _plans);

        Assert.True(await basket.MarkSentAsync(id, This, Ct));
        await NewMenuAsync();

        Assert.Equal(dishes, await DishesAsync(id));
        Assert.Equal("mint", basket.FormFor((await Get.ExecuteAsync(id, This, Ct))!)!.Value);
        var ticked = await Tick.ExecuteAsync(id, This, "mint", TickState.HaveIt, Ct);
        Assert.Null(basket.FormFor(ticked!));
        Assert.False(await basket.MarkSentAsync(id, new IsoWeek(2026, 40), Ct));
    }

    private sealed class Shop : IBasketHandover
    {
        public BasketForm FormFor(IsoWeek week, IReadOnlyList<ShoppingItem> items) =>
            new(new Uri("https://example.com/"), "list", string.Join(',', items.Select(i => i.Key)));
    }

    private static Dictionary<string, IReadOnlyList<Amount>> AllOf(ShoppingListView view) =>
        view.List.Items.ToDictionary(i => i.Key, i => i.Amounts);

    private async Task<Guid[]> DishesAsync(Guid id) =>
        [.. (await Plan.ExecuteAsync(id, This, Ct))!.Dishes.Select(d => d.Recipe.Id)];

    private async Task<decimal> MintAsync(Guid id) =>
        Assert.Single(Assert.Single((await Get.ExecuteAsync(id, This, Ct))!.List.Items).Amounts).Value;

    private async Task<Guid> EnterAsync()
    {
        await NewMenuAsync();
        return (await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct)).Id;
    }

    private int _menusSynced;

    // four dishes the household has not seen yet, in place of the menu before
    private async Task NewMenuAsync()
    {
        List<MenuEntry> entries = [];
        var first = 4 * _menusSynced++ + 1;
        for (var i = first; i < first + 4; i++)
        {
            var recipe = Recipe.Create(new HelloFreshSource($"{i}"), new RecipeContent($"Dish {i}")
            {
                Ingredients = [new("Mint", new Dictionary<int, Amount> { [2] = new(20, Unit.Gram) })],
                Steps = [new RecipeStep("Cook", null)],
                Picture = "p.jpg",
            });
            await _recipes.SaveAsync(new SyncedRecipe(recipe, null, []), Ct);
            entries.Add(new MenuEntry($"d{i}", $"Dish {i}", new Uri("https://example.com/"), recipe.Id, null));
        }

        await _menus.SaveAsync(new WeekMenu(This, entries), Ct);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    }
}
