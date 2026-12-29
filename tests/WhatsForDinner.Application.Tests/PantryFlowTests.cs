using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Tests;

/// <summary>One dish per week, which needs 20 ml of the staple oil and 20 g mint.</summary>
public class PantryFlowTests
{
    private static readonly IsoWeek This = new(2026, 52), Next = new(2026, 53);
    private static readonly IIngredientRepository Ingredients = new InMemoryIngredientRepository();

    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryWeekMenuRepository _menus = new();
    private readonly InMemoryHouseholdRepository _households = new();
    private readonly InMemoryWeekPlanRepository _plans = new();
    private readonly InMemoryShoppingTickRepository _ticks = new();
    private readonly InMemoryPantryRepository _pantry = new();
    private readonly Clock _clock = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LoadPantry Load => new(_pantry, _plans, _recipes, Ingredients, _households, _clock);

    private OpenWeekPlan Open => new(_plans, _menus, _recipes, Ingredients, new InMemoryRecipeRecordRepository(),
        new GetHousehold(_households), Load, _clock);

    private GetWeekPlan Plan => new(Open, _plans, _recipes, _menus, _clock);

    private GetShoppingList List => new(Plan, Load, _ticks, _households);

    private TickShoppingItem Tick => new(List, _ticks, _plans, Load, _pantry, _clock);

    [Fact]
    public async Task What_the_pantry_covers_is_not_on_the_list()
    {
        var id = await EnterAsync();
        await HasAsync(id, "oil", 500, "ml");
        await HasAsync(id, "mint", 15, "g");

        var mint = Assert.Single((await List.ExecuteAsync(id, This, Ct))!.List.Items);

        Assert.Equal(("mint", new Amount(5, Unit.Gram)), (mint.Key, Assert.Single(mint.Amounts)));
    }

    [Fact]
    public async Task This_week_comes_first_when_the_pantry_does_not_last_for_two()
    {
        var id = await EnterAsync();
        await Plan.ExecuteAsync(id, This, Ct);
        await HasAsync(id, "mint", 34, "g");

        Assert.DoesNotContain((await List.ExecuteAsync(id, This, Ct))!.List.Items, i => i.Key == "mint");
        var next = (await List.ExecuteAsync(id, Next, Ct))!.List.Items.Single(i => i.Key == "mint");
        Assert.Equal([new Amount(10, Unit.Gram)], next.Amounts); // this week takes 24 g
    }

    [Fact]
    public async Task An_empty_staple_is_bought_as_a_pack_which_the_tick_puts_into_the_pantry()
    {
        var id = await EnterAsync();
        await HasAsync(id, "oil", null);

        var oil = await OilAsync(id, This);
        Assert.Equal((true, new Amount(500, Unit.Milliliter)), (oil!.IsStockUp, Assert.Single(oil.Amounts)));

        await Tick.ExecuteAsync(id, This, "oil", TickState.Bought, Ct);
        await Tick.ExecuteAsync(id, This, "oil", TickState.Bought, Ct);
        Assert.Equal(500, await RestAsync(id, This));
        Assert.Equal(oil with { Tick = TickState.Bought }, await OilAsync(id, This), Same);
        Assert.Null(await OilAsync(id, Next));

        await Tick.ExecuteAsync(id, This, "oil", null, Ct);
        Assert.Equal(oil, await OilAsync(id, This), Same);
    }

    [Fact]
    public async Task A_staple_ticked_as_there_is_a_full_pack_until_it_is_taken_back()
    {
        var id = await EnterAsync();
        Assert.False((await OilAsync(id, This))!.IsLow);

        await Tick.ExecuteAsync(id, This, "oil", TickState.HaveIt, Ct);
        Assert.Equal(500, await RestAsync(id, This));
        Assert.Null(await OilAsync(id, Next));

        await Tick.ExecuteAsync(id, This, "oil", null, Ct);
        Assert.Empty((await Load.ExecuteAsync(id, Ct)).Stocks);
        Assert.NotNull(await OilAsync(id, This));
    }

    [Fact]
    public async Task Marked_as_empty_after_the_purchase_it_is_to_be_bought_again()
    {
        var id = await EnterAsync();
        await Tick.ExecuteAsync(id, This, "oil", TickState.Bought, Ct);
        await HasAsync(id, "oil", null);

        var oil = await OilAsync(id, This);

        Assert.Equal((null, true), (oil!.Tick, oil.IsStockUp));
    }

    [Fact]
    public async Task Weeks_that_are_over_use_the_pantry_up_unless_a_dish_was_skipped()
    {
        var id = await EnterAsync();
        await HasAsync(id, "oil", 140, "ml");
        var dish = Assert.Single((await Plan.ExecuteAsync(id, This, Ct))!.Dishes);
        Assert.Null(await OilAsync(id, This));

        _clock.Now = _clock.Now.AddDays(7);
        Assert.Equal(116, await RestAsync(id, Next));
        Assert.True((await OilAsync(id, Next))!.IsLow);

        await new SkipDish(Plan, Open, _plans, _clock).ExecuteAsync(id, This, dish.Recipe.Id, true, Ct);
        Assert.Equal(140, await RestAsync(id, Next));
        Assert.Null(await OilAsync(id, Next));
    }

    [Fact]
    public async Task A_dish_whose_staples_are_at_home_is_proposed_first()
    {
        var id = await EnterAsync(new RecipeIngredient("Mint", new Dictionary<int, Amount>()));
        await HasAsync(id, "oil", 500, "ml");

        var plan = await Plan.ExecuteAsync(id, This, Ct);

        Assert.NotEqual("Dish 1", Assert.Single(plan!.Dishes).Recipe.Content.Name);
    }

    [Fact]
    public async Task The_pantry_says_what_is_left_what_is_planned_and_what_to_ask()
    {
        var id = await EnterAsync();
        await Plan.ExecuteAsync(id, This, Ct);
        await Change.CountAsync(id, "oil", new Amount(1.5m, Unit.Liter), Ct);
        await Change.CountAsync(id, "mint", new Amount(15, Unit.Gram), Ct);

        var (mint, oil) = await EntriesAsync(id);
        Assert.Equal((new Amount(15, Unit.Gram), false, PantryState.Low), (mint.Rest!, mint.IsEstimate, mint.State));
        Assert.Equal((new Amount(1.5m, Unit.Liter), false, PantryState.Enough), (oil.Rest!, oil.IsEstimate, oil.State));
        Assert.Equal(new Amount(20, Unit.Milliliter), oil.Planned);

        await Change.ConfirmAsync(id, "mint", Ct);
        _clock.Now = _clock.Now.AddDays(7);

        (mint, oil) = await EntriesAsync(id);
        Assert.Equal((new Amount(8, Unit.Gram), true), (mint.Rest!, mint.IsEstimate)); // confirmed as 32, took 24
        Assert.Equal((new Amount(1.5m, Unit.Liter), true, null), (oil.Rest!, oil.IsEstimate, oil.Planned));
    }

    [Fact]
    public async Task Only_a_staple_is_remembered_as_empty()
    {
        var id = await EnterAsync();
        await HasAsync(id, "oil", 500);
        await HasAsync(id, "mint", 15, "g");

        await Change.MarkEmptyAsync(id, "oil", Ct);
        await Change.MarkEmptyAsync(id, "mint", Ct);
        var oil = Assert.Single(await new GetPantry(Load).ExecuteAsync(id, Ct));
        Assert.Equal(("oil", null, PantryState.Empty), (oil.Ingredient.Id, oil.Rest, oil.State));

        await Change.RemoveAsync(id, "oil", Ct);
        Assert.Empty(await new GetPantry(Load).ExecuteAsync(id, Ct));
    }

    [Fact]
    public async Task Refuses_what_is_not_in_the_catalogue_or_the_pantry()
    {
        var id = await EnterAsync();

        Assert.Equal(DomainError.IngredientUnknown, (await Assert.ThrowsAsync<DomainException>(
            () => Change.CountAsync(id, "moon", new Amount(1, Unit.Gram), Ct))).Error);
        Assert.Equal(DomainError.NotInPantry, (await Assert.ThrowsAsync<DomainException>(
            () => Change.ConfirmAsync(id, "oil", Ct))).Error);
    }

    [Fact]
    public async Task Ticking_off_in_a_recipe_puts_as_much_into_the_pantry_as_the_dish_needs()
    {
        var id = await EnterAsync();
        var recipe = (await Plan.ExecuteAsync(id, This, Ct))!.Proposals[1].Recipe.Id; // not planned
        var tick = new TickRecipeIngredient(Load, _pantry, _recipes, _clock);

        Assert.Equal([[true], [false]], await tick.ExecuteAsync(id, recipe, "Mint", 4, true, [4], ct: Ct));
        Assert.Equal([[true], [true]], await tick.ExecuteAsync(id, recipe, "Oil", 4, true, [4], ct: Ct));

        var (mint, oil) = await EntriesAsync(id);
        Assert.Equal((new Amount(40, Unit.Gram), new Amount(500, Unit.Milliliter)), (mint.Rest!, oil.Rest!));
        var view = await new GetRecipe(_recipes, Load, new GetHousehold(_households)).ExecuteAsync(id, recipe, ct: Ct);
        Assert.All(view!.Ingredients, i => Assert.True(i.IsAtHome[^1]));

        var badges = new GetRecipeBadges(new GetRecipeRecords(new InMemoryRecipeRecordRepository(), _plans, _clock),
            new InMemoryWeekMenuRepository(), Load,
            new GetHousehold(_households), _clock);
        var mark = await badges.ExecuteAsync(id, Ct);
        Assert.Equal(new IngredientsAtHome(2, 2), mark((await _recipes.FindAsync(recipe, Ct))!.Recipe!).AtHome);

        Assert.Equal([[false], [true]], await tick.ExecuteAsync(id, recipe, "Mint", 4, false, [4], ct: Ct));
        Assert.Equal(DomainError.IngredientUnknown, (await Assert.ThrowsAsync<DomainException>(
            () => tick.ExecuteAsync(id, recipe, "Moon", 4, true, [4], ct: Ct))).Error);
        Assert.Null(await tick.ExecuteAsync(id, Guid.NewGuid(), "Mint", 4, true, [4], ct: Ct));
    }

    [Fact]
    public async Task A_missing_basic_is_to_be_bought_until_it_is_there_or_not_wanted()
    {
        var id = await EnterAsync();

        Assert.Equal([new Amount(500, Unit.Gram)], Assert.Single(GetBasics.ToBuy(await BasicsAsync(id))).Amounts);

        await Basics.KeepAsync(id, "rice", false, Ct);
        Assert.Empty(GetBasics.ToBuy(await BasicsAsync(id)));

        await Basics.KeepAsync(id, "rice", true, Ct);
        await Basics.HaveAsync(id, "rice", Ct);
        Assert.Equal(BasicState.AtHome, Assert.Single(await BasicsAsync(id)).State);
        await Assert.ThrowsAsync<DomainException>(() => Basics.HaveAsync(id, "mint", Ct));
    }

    [Fact]
    public async Task What_is_left_of_a_bought_basic_stays_in_the_pantry_and_the_tick_on_the_list()
    {
        var id = await EnterAsync(Rice(150));
        await Plan.ExecuteAsync(id, This, Ct);

        var list = await Tick.ExecuteAsync(id, This, "rice", TickState.Bought, Ct);

        var rice = list!.List.Items.Single(i => i.Key == "rice");
        Assert.Equal((TickState.Bought, new Amount(150, Unit.Gram)), (rice.Tick, Assert.Single(rice.Amounts)));
        _clock.Now = _clock.Now.AddDays(7);
        Assert.Equal(320, await RestAsync(id, Next)); // 500 minus 150 and a fifth
    }

    [Fact]
    public async Task A_basic_that_ran_out_is_offered_for_the_list_and_added_by_hand()
    {
        var id = await EnterAsync();
        Assert.Empty((await List.ExecuteAsync(id, This, Ct))!.Refill);
        await Basics.HaveAsync(id, "rice", Ct);
        await Change.MarkEmptyAsync(id, "rice", Ct);

        var view = await List.ExecuteAsync(id, This, Ct);
        Assert.Equal("rice", Assert.Single(view!.Refill).Ingredient.Id);
        Assert.DoesNotContain(view.List.Items, i => i.Key == "rice");

        view = await new AddBasicToList(List, _ticks).ExecuteAsync(id, This, "rice", Ct);
        var rice = view!.List.Items.Single(i => i.Key == "rice");
        Assert.Equal((null, true), (rice.Tick, rice.IsStockUp));
        Assert.Empty(view.Refill);

        view = await Tick.ExecuteAsync(id, This, "rice", TickState.Bought, Ct);
        Assert.Equal(TickState.Bought, view!.List.Items.Single(i => i.Key == "rice").Tick);
        Assert.Equal(500, (await Load.ExecuteAsync(id, Ct)).Find("rice")!.RestBefore(This));
    }

    [Fact]
    public async Task What_is_merged_counts_as_the_other_ingredient_until_it_is_split_off()
    {
        var id = await EnterAsync();
        await HasAsync(id, "mint", 10, "g");
        await HasAsync(id, "spearmint", 5, "g");
        var merge = new MergeIngredients(Load, _pantry, _households, Ingredients, _clock);

        await merge.ExecuteAsync(id, "spearmint", "mint", Ct);

        var entry = Assert.Single(await new GetPantry(Load).ExecuteAsync(id, Ct));
        Assert.Equal(("mint", new Amount(15, Unit.Gram)), (entry.Ingredient.Id, entry.Rest!));
        Assert.Null((await Load.ExecuteAsync(id, Ct)).Catalogue.Find("spearmint"));
        Assert.Equal("mint",
            Assert.Single((await Load.ExecuteAsync(id, Ct)).Catalogue.Match("Spearmint").Ingredients).Id);
        Assert.Equal(DomainError.MergeNotPossible, (await Assert.ThrowsAsync<DomainException>(
            () => merge.ExecuteAsync(id, "mint", "mint", Ct))).Error);

        await new SplitIngredient(_households).ExecuteAsync(id, "spearmint", Ct);
        Assert.NotNull((await Load.ExecuteAsync(id, Ct)).Catalogue.Find("spearmint"));
    }

    [Fact]
    public async Task A_household_adds_its_own_basics_and_takes_them_away_again()
    {
        var id = await EnterAsync();

        await Assert.ThrowsAsync<DomainException>(() => Basics.KeepAsync(id, "mint", true, Ct));
        await Basics.KeepAsync(id, "oil", true, Ct);

        Assert.Equal(["rice", "oil"], (await BasicsAsync(id)).Select(b => b.Ingredient.Id));

        await Basics.KeepAsync(id, "oil", false, Ct);

        Assert.Equal("rice", Assert.Single(await BasicsAsync(id)).Ingredient.Id);
    }

    private static RecipeIngredient Rice(int grams) =>
        new("Rice", new Dictionary<int, Amount> { [2] = new(grams, Unit.Gram) });

    private ChangeBasics Basics => new(Load, _pantry, _households, Ingredients, _clock);

    private Task<IReadOnlyList<Basic>> BasicsAsync(Guid id) => new GetBasics(Load, _households).ExecuteAsync(id, Ct);

    private ChangePantry Change => new(Load, _pantry, _clock);

    private async Task<(PantryEntry Mint, PantryEntry Oil)> EntriesAsync(Guid id) =>
        await new GetPantry(Load).ExecuteAsync(id, Ct) is [var mint, var oil]
            ? (mint, oil)
            : throw new InvalidOperationException();

    private static readonly IEqualityComparer<ShoppingItem?> Same =
        EqualityComparer<ShoppingItem?>.Create((a, b) => a!.Amounts.SequenceEqual(b!.Amounts)
            && a with { Amounts = [] } == b with { Amounts = [] });

    private async Task<ShoppingItem?> OilAsync(Guid id, IsoWeek week) =>
        (await List.ExecuteAsync(id, week, Ct))!.List.Items.SingleOrDefault(i => i.Key == "oil");

    private async Task<decimal> RestAsync(Guid id, IsoWeek week) =>
        Assert.Single((await Load.ExecuteAsync(id, Ct)).Stocks).RestBefore(week);

    /// <summary>Value null: empty.</summary>
    private async Task HasAsync(Guid id, string ingredientId, decimal? value, string unit = "ml")
    {
        var ingredient = (await Ingredients.LoadAsync(Ct)).Find(ingredientId)!;
        var item = PantryItem.New(id, ingredient, Unit.Of(unit));
        if (value is { } v) item.Count(new Amount(v, Unit.Of(unit)), ingredient, _clock.Now);
        else item.MarkEmpty(ingredient, _clock.Now);
        await _pantry.SaveAsync(item, Ct);
    }

    private async Task<Guid> EnterAsync(params RecipeIngredient[] ofFirst)
    {
        List<MenuEntry> entries = [];
        for (var i = 1; i <= 4; i++)
        {
            var recipe = Recipe.Create(new HelloFreshSource($"{i}"), new RecipeContent($"Dish {i}")
            {
                Ingredients = i == 1 && ofFirst.Length > 0 ? ofFirst
                    :
                    [
                        new("Mint", new Dictionary<int, Amount> { [2] = new(20, Unit.Gram) }),
                        new("Oil", new Dictionary<int, Amount> { [2] = new(20, Unit.Milliliter) }),
                    ],
                Steps = [new RecipeStep("Cook", null)],
                Picture = "p.jpg",
            });
            await _recipes.SaveAsync(new SyncedRecipe(recipe, null, []), Ct);
            entries.Add(new MenuEntry($"d{i}", $"Dish {i}", new Uri("https://example.com/"), recipe.Id, null));
        }

        await _menus.SaveAsync(new WeekMenu(This, entries), Ct);
        var id = (await new EnterHousehold(_households).ExecuteAsync("anna", ct: Ct)).Id;
        await new ChangeHouseholdSettings(_households, new GetHousehold(_households))
            .ExecuteAsync(id, dishesPerWeek: 1, defaultServings: 2, proposalCount: null, ct: Ct);
        return id;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    }
}
