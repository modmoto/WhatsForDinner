using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Households;

/// <summary>By recipe id; a recipe without an entry has no rating and was never planned.</summary>
public sealed class GetRecipeRecords(IRecipeRecordRepository records, IWeekPlanRepository plans, IClock clock)
{
    public async Task<IReadOnlyDictionary<Guid, RecipeRecord>> ExecuteAsync(
        Guid householdId, CancellationToken ct = default) =>
        RecipeRecord.Of(householdId, await records.ListAsync(householdId, ct),
            await plans.ListBeforeAsync(householdId, IsoWeek.Of(clock.Now), int.MaxValue, ct));
}

/// <summary>What the card of a recipe shows of the household: its rating or else a badge, and what is at home.</summary>
public sealed record CardMark(
    int? Rating, RecipeBadge? Badge, IngredientsAtHome AtHome, IReadOnlyList<string> FilterKeys);

/// <summary>The mark of any recipe for this household.</summary>
public sealed class GetRecipeBadges(GetRecipeRecords records, IWeekMenuRepository menus, LoadPantry load,
    GetHousehold households, IClock clock)
{
    public async Task<Func<Recipe, CardMark>> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var known = await records.ExecuteAsync(householdId, ct);
        var week = IsoWeek.Of(clock.Now);
        var fresh = (await menus.AllAsync(ct)).Where(m => m.Week.WeeksSince(week) >= 0)
            .SelectMany(m => m.Entries).Where(e => e.IsNew).Select(e => e.RecipeId).OfType<Guid>().ToHashSet();
        var pantry = await load.ExecuteAsync(householdId, ct);
        var servings = (await households.ExecuteAsync(householdId, ct)).Settings.DefaultServings;
        return recipe =>
        {
            var record = known.GetValueOrDefault(recipe.Id) ?? new RecipeRecord(householdId, recipe.Id);
            return new CardMark(record.Rating, record.Badge(fresh.Contains(recipe.Id)), pantry.AtHomeFor(recipe, servings),
                pantry.Catalogue.FilterKeys(recipe.Content));
        };
    }
}

/// <summary>Rating, favorite and block of a recipe. Null: there is no such recipe for this household.</summary>
public sealed class GiveFeedback(IRecipeRecordRepository records, IRecipeRepository recipes, IWeekPlanRepository plans,
    GetRecipeRecords get, IClock clock)
{
    public async Task<RecipeRecord?> RateAsync(
        Guid householdId, Guid recipeId, int? stars, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is not { } record) return null;
        var rated = record with { Rating = stars };
        // what is cooked this week must not be swapped away for being rated badly
        if (await plans.FindAsync(householdId, IsoWeek.Of(clock.Now), ct) is { } plan && plan.Choose(recipeId))
            await plans.SaveAsync(plan, ct);
        await records.SaveAsync(rated, ct);
        return rated;
    }

    public async Task<RecipeRecord?> MarkFavoriteAsync(
        Guid householdId, Guid recipeId, bool isFavorite, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is not { } record) return null;
        var marked = record.WithFavorite(isFavorite);
        await records.SaveAsync(marked, ct);
        return marked;
    }

    /// <summary>This week's dish stays, it may be bought or cooked already; later weeks give it up.</summary>
    public async Task<RecipeRecord?> BlockAsync(
        Guid householdId, Guid recipeId, bool isBlocked, CancellationToken ct = default)
    {
        if (await FindAsync(householdId, recipeId, ct) is not { } record) return null;
        var blocked = record.WithBlocked(isBlocked);
        await records.SaveAsync(blocked, ct);
        if (isBlocked) await TakeOffPlansAsync(householdId, recipeId, ct);
        return blocked;
    }

    private async Task TakeOffPlansAsync(Guid householdId, Guid recipeId, CancellationToken ct)
    {
        var name = Dish.NameOf((await recipes.FindAsync(recipeId, ct))!.Recipe.Content.Name);
        var thisWeek = IsoWeek.Of(clock.Now);
        foreach (var week in WeekPlan.OpenWeeks(clock.Now))
        {
            if (await plans.FindAsync(householdId, week, ct) is not { } plan) continue;
            var versions = (await recipes.ListAsync([.. plan.Dishes.Select(d => d.RecipeId)], ct))
                .Where(r => Dish.NameOf(r.Content.Name) == name).Select(r => r.Id).ToList();
            var changed = week == thisWeek
                ? versions.Count(plan.Choose) > 0
                : plan.Drop(versions);
            if (changed) await plans.SaveAsync(plan, ct);
        }
    }

    private async Task<RecipeRecord?> FindAsync(Guid householdId, Guid recipeId, CancellationToken ct)
    {
        if ((await recipes.FindAsync(recipeId, ct))?.Recipe is not { } recipe || !recipe.IsVisibleTo(householdId))
            return null;
        return (await get.ExecuteAsync(householdId, ct)).GetValueOrDefault(recipeId)
               ?? new RecipeRecord(householdId, recipeId);
    }
}
