using System.Globalization;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class WeekPlanTests
{
    private static readonly IsoWeek Week = new(2026, 53);

    private static readonly IngredientCatalogue Catalogue = new(
    [
        Ingredient("beef", IngredientKind.Meat, Aisle.Meat),
        Ingredient("duck", IngredientKind.Meat, Aisle.Meat),
        Ingredient("bacon", IngredientKind.Meat, Aisle.Meat),
        Ingredient("broth", IngredientKind.Meat, Aisle.SaucesAndOils),
        Ingredient("salmon", IngredientKind.Fish, Aisle.Fish),
        Ingredient("trout", IngredientKind.Fish, Aisle.Fish),
        Ingredient("cheese", IngredientKind.OtherAnimal, Aisle.Dairy),
        Ingredient("rice", IngredientKind.Plant, Aisle.PastaAndGrains),
        Ingredient("water", IngredientKind.Plant, Aisle.NotBought),
        new Ingredient("saffron", "saffron")
            { Kind = IngredientKind.Plant, Aisle = Aisle.Spices, IsStaple = true, Pack = new(1, Unit.Gram) },
    ]);

    private readonly Household _household = Household.Create("anna");
    private readonly List<Recipe> _menu = [];
    private readonly List<Recipe> _others = [];
    private readonly Dictionary<Guid, RecipeHistory> _history = [];

    [Fact]
    public void An_untouched_week_has_the_dishes_picked_for_the_default_servings()
    {
        _household.Change(new HouseholdSettings(2, 4, null));
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");

        var plan = Plan();

        Assert.Equal((_household.Id, Week), (plan.HouseholdId, plan.Week));
        Assert.Equal(["Dish 1", "Dish 2", "Dish 3", "Dish 4", "Dish 5"], Proposed(plan));
        Assert.Equal(plan.Proposals.Take(2).Select(id => new PlannedDish(id, 4)), plan.Dishes);
    }

    [Fact]
    public void Proposes_as_many_as_the_menu_has_unless_the_household_says_otherwise()
    {
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");
        for (var i = 1; i <= 5; i++) Other($"Old dish {i}");

        Assert.Equal(5, Plan().Proposals.Count);

        _household.Change(new HouseholdSettings(3, 2, 7));
        Assert.Equal(7, Plan().Proposals.Count);
        Assert.Equal(3, Plan().Dishes.Count);
    }

    [Fact]
    public void Other_dishes_take_the_places_of_menu_dishes_the_profile_rules_out()
    {
        InMenu("Steak", Of("beef", 200));
        for (var i = 1; i <= 3; i++) InMenu($"Dish {i}");
        Other("Old dish");
        _household.Change(new DietProfile(Diet.Vegetarian, [], false, []));

        Assert.Equal(["Dish 1", "Dish 2", "Dish 3", "Old dish"], Proposed(Plan()));
    }

    [Fact]
    public void Without_a_menu_there_are_still_the_dishes_of_the_week()
    {
        for (var i = 1; i <= 5; i++) Other($"Old dish {i}");

        var plan = WeekPlan.Create(new ProposalRequest(Week, _household, Catalogue, null, _others));

        Assert.Equal((3, 3), (plan.Proposals.Count, plan.Dishes.Count));
    }

    [Fact]
    public void Too_few_recipes_make_a_shorter_plan()
    {
        InMenu("Only dish");

        Assert.Single(Plan().Dishes);
        Assert.Empty(WeekPlan.Create(new ProposalRequest(Week, _household, Catalogue, null, [])).Proposals);
    }

    [Fact]
    public void Never_proposes_what_is_incomplete_disliked_or_belongs_to_others()
    {
        InMenu("Good");
        InMenu("Rated 3", history: new() { Rating = 3 });
        InMenu("Rated 2", history: new() { Rating = 2, IsFavorite = true });
        Add(_menu, new RecipeContent("No ingredients") { Steps = [new("Cook", null)], Picture = "p.jpg" });
        Add(_menu, new RecipeContent("No steps") { Ingredients = [Of("rice", 100)], Picture = "p.jpg" });
        Add(_menu, new RecipeContent("No picture") { Ingredients = [Of("rice", 100)], Steps = [new("Cook", null)] });
        Add(_others, Content("Secret"), new HouseholdSource(Guid.NewGuid()));

        Assert.Equal(["Good", "Rated 3"], Proposed(Plan()));
    }

    [Fact]
    public void The_same_name_is_proposed_once_and_the_better_one_wins()
    {
        InMenu("Moon soup", Of("rice", 100));
        InMenu("moon soup", history: new() { IsFavorite = true });

        Assert.Equal(["moon soup"], Proposed(Plan()));
    }

    [Fact]
    public void Orders_by_what_the_household_likes_and_puts_recently_cooked_dishes_last()
    {
        _household.Change(new HouseholdSettings(1, 2, 8));
        InMenu("Cooked", history: new() { IsFavorite = true, Rating = 5, LastCooked = new(2026, 47) });
        InMenu("Menu");
        InMenu("Cooked long ago", history: new() { LastCooked = new(2026, 46) });
        InMenu("Rated", history: new() { Rating = 4 });
        InMenu("Rated favorite", history: new() { Rating = 5, IsFavorite = true });
        Other("Old");
        Other("Old favorite", new() { IsFavorite = true });

        Assert.Equal(["Rated favorite", "Rated", "Menu", "Cooked long ago", "Old favorite", "Old", "Cooked"],
            Proposed(Plan()));
    }

    [Fact]
    public void An_own_recipe_comes_back_after_some_weeks()
    {
        _household.Change(new HouseholdSettings(1, 2, 4));
        InMenu("Menu");
        Own("New");
        Own("Proposed long ago", new() { LastProposed = new(2026, 48) });
        Own("Proposed lately", new() { LastProposed = new(2026, 49) });

        Assert.Equal(["New", "Proposed long ago", "Menu", "Proposed lately"], Proposed(Plan()));
    }

    [Fact]
    public void Only_some_of_the_picked_dishes_are_own_recipes()
    {
        for (var i = 1; i <= 3; i++) InMenu($"Menu {i}");
        for (var i = 1; i <= 3; i++) Own($"Own {i}");

        Assert.Equal(["Own 1", "Menu 1", "Menu 2"], Picked(Plan()));
    }

    [Fact]
    public void Staples_at_home_decide_between_equally_good_dishes()
    {
        InMenu("Plain");
        InMenu("Golden", Of("saffron", 1));

        Assert.Equal(["Plain", "Golden"], Proposed(Plan()));
        Assert.Equal(["Golden", "Plain"], Proposed(Plan(atHome: "saffron")));
    }

    [Fact]
    public void Picked_dishes_differ_in_cuisine_and_main_ingredient()
    {
        InMenu("Pasta 1", "Italian", Of("cheese", 200));
        InMenu("Pasta 2", "Italian", Of("beef", 200));
        InMenu("Cheese pie", "French", Of("cheese", 200));
        InMenu("Rice", "Thai", Of("rice", 200));
        InMenu("Salmon", "Nordic", Of("salmon", 200));

        Assert.Equal(["Pasta 1", "Rice", "Salmon"], Picked(Plan()));
    }

    [Fact]
    public void Variety_neither_leaves_a_place_empty_nor_brings_back_a_dish_too_early()
    {
        InMenu("Pasta 1", "Italian");
        InMenu("Pasta 2", "Italian");
        InMenu("Pasta 3", "Italian");
        InMenu("Curry", "Indian", history: new() { LastCooked = new(2026, 52) });

        Assert.Equal(["Pasta 1", "Pasta 2", "Pasta 3"], Picked(Plan()));
    }

    [Fact]
    public void A_full_week_may_repeat_a_cuisine_but_not_beyond_a_quarter()
    {
        _household.Change(new HouseholdSettings(8, 2, null));
        for (var i = 1; i <= 8; i++) InMenu($"Pasta {i}", "Italian");
        for (var i = 1; i <= 6; i++) InMenu($"Other {i}", $"Cuisine {i}");

        Assert.Equal(2, Picked(Plan()).Count(n => n.StartsWith("Pasta")));
    }

    [Fact]
    public void Dishes_to_choose_from_are_mixed_as_long_as_they_are_equally_good()
    {
        _household.Change(new HouseholdSettings(2, 2, null));
        InMenu("Pick 1", "Greek", history: new() { IsFavorite = true });
        InMenu("Pick 2", "Thai", history: new() { IsFavorite = true });
        InMenu("Pasta 1", "Italian");
        InMenu("Pasta 2", "Italian");
        InMenu("Curry", "Indian");
        InMenu("Pasta 3", "Italian", history: new() { LastCooked = new(2026, 52) });
        InMenu("Pasta 4", "Italian");

        Assert.Equal(["Pick 1", "Pick 2", "Pasta 1", "Curry", "Pasta 2", "Pasta 4", "Pasta 3"], Proposed(Plan()));
    }

    [Fact]
    public void Wishes_are_filled_first_each_by_a_dish_of_its_own()
    {
        InMenu("Rice 1");
        InMenu("Rice 2");
        InMenu("Beef", Of("beef", 200));
        InMenu("Salmon", Of("salmon", 200));

        var plan = Plan(DishWish.Fish, DishWish.Meat);

        Assert.Equal(["Salmon", "Beef", "Rice 1"], Picked(plan));
        Assert.Equal([DishWish.Fish, DishWish.Meat], plan.Mix);
        Assert.Empty(plan.UnfilledWishes);
    }

    [Fact]
    public void A_wish_nobody_can_fill_becomes_a_normal_dish_and_is_reported()
    {
        for (var i = 1; i <= 4; i++) InMenu($"Rice {i}");

        var plan = Plan(DishWish.Fish, DishWish.Vegetarian);

        Assert.Equal(3, plan.Dishes.Count);
        Assert.Equal([DishWish.Fish], plan.UnfilledWishes);
    }

    [Fact]
    public void A_dish_that_fits_two_wishes_goes_where_nothing_else_fits()
    {
        InMenu("Light salmon", 400, Of("salmon", 200));
        InMenu("Trout", 900, Of("trout", 200));
        InMenu("Beef", 900, Of("beef", 200));

        Assert.Equal(["Trout", "Light salmon", "Beef"], Picked(Plan(DishWish.Fish, DishWish.ReducedCalories)));
        Assert.Equal(["Light salmon", "Trout", "Beef"], Picked(Plan(DishWish.ReducedCalories, DishWish.Fish)));
    }

    [Fact]
    public void Wishes_beyond_the_dishes_of_the_week_stay_open()
    {
        _household.Change(new HouseholdSettings(1, 2, null));
        InMenu("Salmon", Of("salmon", 200));
        InMenu("Beef", Of("beef", 200));

        var plan = Plan(DishWish.Meat, DishWish.Fish);

        Assert.Equal(["Beef"], Picked(plan));
        Assert.Equal([DishWish.Fish], plan.UnfilledWishes);
    }

    [Theory]
    [InlineData(DishWish.Meat, "beef", 200, true)]
    [InlineData(DishWish.Meat, "broth", 4, false)]
    [InlineData(DishWish.Meat, "salmon", 200, false)]
    [InlineData(DishWish.Fish, "salmon", 200, true)]
    [InlineData(DishWish.Vegetarian, "cheese", 200, true)]
    [InlineData(DishWish.Vegetarian, "broth", 4, false)]
    [InlineData(DishWish.Vegetarian, "comet dust", 4, false)]
    public void A_wish_looks_at_the_ingredients(DishWish wish, string ingredient, int grams, bool met) =>
        Assert.Equal(met, wish.IsMetBy(Content("Dish", Of("rice", 300), Of(ingredient, grams)), Catalogue));

    [Theory]
    [InlineData(650, true)]
    [InlineData(651, false)]
    [InlineData(null, false)]
    public void Reduced_calories_need_a_known_low_value(int? calories, bool met) => Assert.Equal(met,
        DishWish.ReducedCalories.IsMetBy(new RecipeContent("Dish") { CaloriesPerServing = calories }, Catalogue));

    [Fact]
    public void The_main_ingredient_is_the_heaviest_meat_or_fish_or_else_the_heaviest_of_all()
    {
        Assert.Equal("salmon", Main(Of("rice", 300), Of("bacon", 60), Of("salmon", 200)));
        Assert.Equal("duck", Main(Of("rice", 300), Of("bacon", 100), Of("duck", 2, Unit.Piece)));
        Assert.Equal("rice", Main(Of("rice", 150), Of("cheese", 40), Of("broth", 4), Of("water", 500)));
        Assert.Equal("comet dust", Main(Of("rice", 150), Of("comet dust", 250)));
        Assert.Null(Main(Of("rice", 2, Unit.Pack)));

        static string? Main(params RecipeIngredient[] ingredients) =>
            MainIngredient.Of(new RecipeContent("Dish") { Ingredients = ingredients }, Catalogue)?.Key;
    }

    [Fact]
    public void A_plan_stays_as_it_is_as_long_as_nothing_changes()
    {
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");
        var plan = Plan();

        Assert.False(plan.Refresh(Request()));
    }

    [Fact]
    public void What_comes_into_the_pantry_does_not_change_a_plan()
    {
        for (var i = 1; i <= 4; i++) InMenu($"Dish {i}");
        InMenu("Same name", Of("rice", 1));
        Other("Same name");
        Add(_others, Content("Same name", Of("saffron", 1)));
        var plan = Plan();

        Assert.False(plan.Refresh(Request() with { AtHome = new HashSet<string> { "saffron" } }));
    }

    [Fact]
    public void A_plan_without_a_menu_is_filled_when_the_menu_arrives()
    {
        var plan = WeekPlan.Create(new ProposalRequest(Week, _household, Catalogue, null, []));
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");

        Assert.True(plan.Refresh(Request()));
        Assert.Equal((5, 3), (plan.Proposals.Count, plan.Dishes.Count));
    }

    [Fact]
    public void Chosen_dishes_keep_their_places_when_the_plan_is_computed_again()
    {
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");
        var plan = Plan();
        plan.Add(_menu[4], Request(), plan.Dishes[1].RecipeId);
        InMenu("Favorite", history: new() { IsFavorite = true });

        Assert.True(plan.Refresh(Request()));

        Assert.Equal(["Favorite", "Dish 5", "Dish 1"], Picked(plan));
        Assert.Equal(new PlannedDish(plan.Dishes[1].RecipeId, 2) { IsChosen = true }, plan.Dishes[1]);
    }

    [Fact]
    public void Every_dish_follows_the_households_servings()
    {
        for (var i = 1; i <= 3; i++) InMenu($"Dish {i}");
        var plan = Plan();
        plan.Choose(plan.Dishes[0].RecipeId);
        _household.Change(new HouseholdSettings(3, 4, null));

        Assert.True(plan.Refresh(Request()));

        Assert.All(plan.Dishes, d => Assert.Equal(4, d.Servings));
    }

    [Fact]
    public void Servings_of_its_own_in_a_stored_plan_are_dropped()
    {
        for (var i = 1; i <= 3; i++) InMenu($"Dish {i}");
        var plan = Plan();
        var stored = WeekPlan.Restore(plan.HouseholdId, plan.Week, plan.Mix, false, plan.Proposals,
            [.. plan.Dishes.Select(d => d with { Servings = 5 })], plan.UnfilledWishes, plan.Basis);

        Assert.True(stored.Refresh(Request()));

        Assert.Equal(plan.Dishes, stored.Dishes);
    }

    [Fact]
    public void A_chosen_dish_the_household_no_longer_eats_is_replaced()
    {
        InMenu("Rice 1");
        InMenu("Rice 2");
        InMenu("Rice 3");
        InMenu("Steak", Of("beef", 200));
        var plan = Plan();
        plan.Add(_menu[3], Request(), plan.Dishes[0].RecipeId);
        _household.Change(new DietProfile(Diet.Vegetarian, [], false, []));

        plan.Refresh(Request());

        Assert.DoesNotContain("Steak", Proposed(plan));
        Assert.Equal(3, plan.Dishes.Count);
    }

    [Fact]
    public void Fewer_dishes_per_week_keep_the_chosen_one()
    {
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");
        var plan = Plan();
        plan.Choose(plan.Dishes[2].RecipeId);
        _household.Change(new HouseholdSettings(1, 2, null));

        plan.Refresh(Request());

        Assert.Equal(["Dish 3"], Picked(plan));
    }

    [Fact]
    public void A_mix_of_its_own_beats_the_general_one_until_it_is_taken_back()
    {
        for (var i = 1; i <= 3; i++) InMenu($"Rice {i}");
        InMenu("Salmon", Of("salmon", 200));
        InMenu("Beef", Of("beef", 200));
        var plan = Plan(DishWish.Meat);

        plan.Change([DishWish.Fish], Request());

        Assert.Equal(["Salmon", "Rice 1", "Rice 2"], Picked(plan));
        Assert.True(plan.HasOwnMix);

        plan.Change(null, Request());

        Assert.Equal(["Beef", "Rice 1", "Rice 2"], Picked(plan));
        Assert.Equal([DishWish.Meat], plan.Mix);
        Assert.False(plan.HasOwnMix);
    }

    [Fact]
    public void A_chosen_dish_that_fulfils_a_wish_leaves_the_places_to_the_other_wishes()
    {
        InMenu("Salmon", Of("salmon", 200));
        InMenu("Trout", Of("trout", 200));
        InMenu("Rice");
        InMenu("Beef", Of("beef", 200));
        var plan = Plan();
        plan.Choose(_menu[0].Id);

        plan.Change([DishWish.Fish, DishWish.Meat], Request());

        Assert.Equal(["Salmon", "Beef", "Trout"], Picked(plan));
        Assert.Empty(plan.UnfilledWishes);
    }

    [Fact]
    public void What_was_planned_the_weeks_before_counts_as_cooked_unless_skipped()
    {
        _household.Change(new HouseholdSettings(1, 2, null));
        InMenu("Soup");
        InMenu("Pie");
        var last = WeekPlan.Create(Request() with { Week = new IsoWeek(2026, 52) });

        Assert.Equal(["Pie"], Picked(WeekPlan.Create(Request(), [last])));

        last.Skip(_menu[0].Id, true);
        Assert.Equal(["Soup"], Picked(WeekPlan.Create(Request(), [last])));
    }

    [Fact]
    public void Skipping_a_dish_of_an_earlier_week_does_not_shuffle_a_planned_week()
    {
        _household.Change(new HouseholdSettings(1, 2, null));
        InMenu("Soup");
        InMenu("Pie");
        var last = WeekPlan.Create(Request() with { Week = new IsoWeek(2026, 52) });
        var plan = WeekPlan.Create(Request(), [last]);

        last.Skip(_menu[0].Id, true);
        Assert.False(plan.Refresh(Request(), [last]));

        last.Add(_menu[1], Request(), _menu[0].Id);
        Assert.True(plan.Refresh(Request(), [last]));
        Assert.Equal(["Soup"], Picked(plan));
    }

    [Fact]
    public void A_dish_added_overwrites_what_only_the_app_picked_the_last_one_first()
    {
        for (var i = 1; i <= 7; i++) InMenu($"Dish {i}");
        var plan = Plan();

        plan.Add(_menu[3], Request());
        Assert.Equal(["Dish 1", "Dish 2", "Dish 4"], Picked(plan));
        Assert.Equal([false, false, true], plan.Dishes.Select(d => d.IsChosen));

        plan.Add(_menu[0], Request()); // already there: only chosen now
        plan.Add(_menu[4], Request());
        Assert.Equal(["Dish 1", "Dish 5", "Dish 4"], Picked(plan));

        Assert.Equal(DomainError.WeekFull, Error(() => plan.Add(_menu[5], Request())));
        plan.Add(_menu[5], Request(), _menu[4].Id);
        Assert.Equal(["Dish 1", "Dish 6", "Dish 4"], Picked(plan));
        Assert.Equal(DomainError.DishNotPlanned, Error(() => plan.Add(_menu[6], Request(), _menu[4].Id)));
    }

    [Fact]
    public void A_dish_added_fills_a_removed_or_missing_one_before_it_overwrites_another()
    {
        for (var i = 1; i <= 5; i++) InMenu($"Dish {i}");
        var plan = Plan();
        plan.Skip(_menu[0].Id, true);

        plan.Add(_menu[4], Request());

        Assert.Equal(["Dish 5", "Dish 2", "Dish 3"], Picked(plan));

        var empty = WeekPlan.Create(new ProposalRequest(Week, _household, Catalogue, null, []));
        empty.Add(_menu[0], Request());
        Assert.Equal([new PlannedDish(_menu[0].Id, 2) { IsChosen = true }], empty.Dishes);
    }

    [Fact]
    public void Chosen_dishes_stay_even_if_they_would_not_be_proposed()
    {
        for (var i = 1; i <= 3; i++) InMenu($"Dish {i}");
        Other("Dish 1");
        Add(_others, new RecipeContent("Own without picture"), new HouseholdSource(_household.Id));
        var plan = Plan();
        plan.Add(_menu[0], Request());
        plan.Add(_others[0], Request());
        plan.Add(_others[1], Request());
        InMenu("New on the menu");

        Assert.True(plan.Refresh(Request()));

        Assert.Equal([_menu[0].Id, _others[1].Id, _others[0].Id], plan.Dishes.Select(d => d.RecipeId));
    }

    [Fact]
    public void What_the_household_does_not_eat_cannot_be_added()
    {
        InMenu("Rice");
        InMenu("Steak", Of("beef", 200));
        _household.Change(new DietProfile(Diet.Vegetarian, [], false, []));

        Assert.Equal(DomainError.RecipeNotAllowed, Error(() => Plan().Add(_menu[1], Request())));
    }

    private static DomainError Error(Action action) => Assert.Throws<DomainException>(action).Error;

    [Theory]
    [InlineData("2026-12-23T22:59:00Z", new[] { 52 })] // Wednesday 23:59 in Berlin
    [InlineData("2026-12-23T23:00:00Z", new[] { 52, 53 })]
    [InlineData("2026-12-27T22:59:00Z", new[] { 52, 53 })] // Sunday 23:59
    [InlineData("2026-12-27T23:00:00Z", new[] { 53 })]
    public void The_next_week_opens_on_thursday_in_Berlin(string now, int[] weeks) => Assert.Equal(
        weeks.Select(w => new IsoWeek(2026, w)),
        WeekPlan.OpenWeeks(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture)));

    [Fact]
    public void Weeks_are_counted_across_the_year()
    {
        Assert.Equal(1, new IsoWeek(2027, 1).WeeksSince(new(2026, 53)));
        Assert.Equal(53, new IsoWeek(2027, 1).WeeksSince(new(2026, 1)));
        Assert.Equal(-2, new IsoWeek(2026, 52).WeeksSince(new(2027, 1)));
    }

    private WeekPlan Plan(params DishWish[] mix) => Plan(mix, []);
    private WeekPlan Plan(string atHome) => Plan([], [atHome]);

    private WeekPlan Plan(DishWish[] mix, HashSet<string> atHome)
    {
        var settings = _household.Settings;
        _household.Change(new HouseholdSettings(
            settings.DishesPerWeek, settings.DefaultServings, settings.ProposalCount, mix));
        return WeekPlan.Create(Request() with { AtHome = atHome });
    }

    private ProposalRequest Request()
    {
        var entries = _menu.Select((r, i) =>
            new MenuEntry($"d{i}", r.Content.Name, new Uri("https://example.com/"), r.Id, null));
        // the order of the recipes must not matter for those of the menu
        return new ProposalRequest(Week, _household, Catalogue, new WeekMenu(Week, [.. entries]),
            [.. _others, .. _menu.AsEnumerable().Reverse()]) { History = _history };
    }

    private List<string> Proposed(WeekPlan plan) => [.. plan.Proposals.Select(NameOf)];
    private List<string> Picked(WeekPlan plan) => [.. plan.Dishes.Select(d => NameOf(d.RecipeId))];
    private string NameOf(Guid id) => _menu.Concat(_others).Single(r => r.Id == id).Content.Name;

    private void InMenu(string name, params RecipeIngredient[] ingredients) => Add(_menu, Content(name, ingredients));

    private void InMenu(string name, RecipeHistory history) => Add(_menu, Content(name), history: history);

    private void InMenu(string name, int calories, params RecipeIngredient[] ingredients) =>
        Add(_menu, Content(name, ingredients, calories: calories));

    private void InMenu(string name, string cuisine, params RecipeIngredient[] ingredients) =>
        Add(_menu, Content(name, ingredients, cuisine));

    private void InMenu(string name, string cuisine, RecipeHistory history) =>
        Add(_menu, Content(name, [], cuisine), history: history);

    private void Other(string name, RecipeHistory? history = null) => Add(_others, Content(name), history: history);

    private void Own(string name, RecipeHistory? history = null) =>
        Add(_others, Content(name), new HouseholdSource(_household.Id), history);

    private void Add(List<Recipe> list, RecipeContent content, RecipeSource? source = null,
        RecipeHistory? history = null)
    {
        var recipe = Recipe.Create(source ?? new HelloFreshSource(content.Name), content);
        list.Add(recipe);
        if (history is not null) _history[recipe.Id] = history;
    }

    private static RecipeContent Content(string name, params RecipeIngredient[] ingredients) =>
        Content(name, ingredients, null);

    private static RecipeContent Content(string name, RecipeIngredient[] ingredients, string? cuisine = null,
        int? calories = null) => new(name)
    {
        // without an amount the default ingredient is no main ingredient, so it does not limit the variety
        Ingredients = ingredients.Length > 0 ? ingredients : [new("rice", new Dictionary<int, Amount>())],
        Steps = [new("Cook", null)],
        Picture = "p.jpg",
        Cuisines = cuisine is null ? [] : [cuisine],
        CaloriesPerServing = calories,
    };

    private static RecipeIngredient Of(string name, int amount, Unit? unit = null) =>
        new(name, new Dictionary<int, Amount> { [2] = new(amount, unit ?? Unit.Gram) });

    private static Ingredient Ingredient(string id, IngredientKind kind, Aisle aisle) =>
        new(id, id) { Kind = kind, Aisle = aisle };
}
