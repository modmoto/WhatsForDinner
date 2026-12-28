using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

/// <summary>A plan that can still be changed, with what it was computed from.</summary>
public sealed record OpenPlan(WeekPlan Plan, ProposalRequest Request, IReadOnlyList<WeekPlan> Earlier);

/// <summary>Creates the plan of an open week when it is first opened, and brings it up to date afterwards.</summary>
public sealed class OpenWeekPlan(IWeekPlanRepository plans, IWeekMenuRepository menus, IRecipeRepository recipes,
    IIngredientRepository ingredients, IRecipeRecordRepository records, GetHousehold households, LoadPantry pantry, IClock clock)
{
    // enough for the longest memory of the proposals, which is six weeks
    private const int EarlierPlans = 6;

    // recipes of the menus before fill the places of dishes the household does not eat, and a menu not yet there
    private const int WeeksOfMenus = 4;

    public async Task<OpenPlan> ExecuteAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var open = WeekPlan.OpenWeeks(clock.Now);
        if (!open.Contains(week))
            throw new DomainException(week.Exists && week.WeeksSince(open[0]) < 0
                ? DomainError.WeekOver
                : DomainError.WeekNotOpen);

        var plan = await plans.FindAsync(householdId, week, ct);
        var earlier = await plans.ListBeforeAsync(householdId, week, EarlierPlans, ct);
        List<WeekMenu> recent =
        [
            .. (await menus.AllAsync(ct)).Where(m => week.WeeksSince(m.Week) is >= 0 and <= WeeksOfMenus)
                .OrderBy(m => week.WeeksSince(m.Week)),
        ];
        var feedback = await records.ListAsync(householdId, ct);
        var own = (await recipes.OwnAsync(householdId, ct)).Select(r => r.Id).Order();
        Guid[] ids =
        [
            .. recent.SelectMany(m => m.Entries).Select(e => e.RecipeId).OfType<Guid>()
                .Concat(plan?.Dishes.Where(d => d.IsChosen).Select(d => d.RecipeId) ?? [])
                // favorites come back even when no recent menu has them
                .Concat(feedback.Where(r => r.IsFavorite).Select(r => r.RecipeId).Order())
                // the names of blocked dishes are needed to leave out their other versions
                .Concat(feedback.Where(r => r.IsBlocked).Select(r => r.RecipeId).Order())
                // the household's own are proposed now and then
                .Concat(own)
                .Distinct(),
        ];
        var places = ids.Index().ToDictionary(i => i.Item, i => i.Index);
        var household = await households.ExecuteAsync(householdId, ct);
        var atHome = (await pantry.ExecuteAsync(householdId, ct)).Stocks.Where(s => s.RestBefore(week) > 0)
            .Select(s => s.Ingredient.Id).ToHashSet();
        // recipes still name what is merged away
        atHome.UnionWith(household.Merges.Where(m => atHome.Contains(m.Value)).Select(m => m.Key).ToList());
        var request = new ProposalRequest(week, household,
            await ingredients.LoadAsync(ct), recent.Find(m => m.Week == week),
            [.. (await recipes.ListAsync(ids, ct)).OrderBy(r => places[r.Id])])
        {
            History = feedback.ToDictionary(r => r.RecipeId,
                r => new RecipeHistory { Rating = r.Rating, IsFavorite = r.IsFavorite, IsBlocked = r.IsBlocked }),
            AtHome = atHome,
        };

        if (plan is null)
        {
            plan = WeekPlan.Create(request, earlier);
            await plans.SaveAsync(plan, ct);
        }
        else if (plan.Refresh(request, earlier))
        {
            await plans.SaveAsync(plan, ct);
        }

        return new OpenPlan(plan, request, earlier);
    }
}
