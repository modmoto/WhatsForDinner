using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Pantry;

/// <summary>Weeks nobody has opened yet have no plan, so they need nothing.</summary>
public sealed class LoadPantry(IPantryRepository pantry, IWeekPlanRepository plans, IRecipeRepository recipes,
    IIngredientRepository ingredients, IHouseholdRepository households, IClock clock)
{
    public async Task<HouseholdPantry> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var household = await households.FindAsync(householdId, ct);
        var catalogue = (await ingredients.LoadAsync(ct))
            .Merging(household?.Merges ?? new Dictionary<string, string>())
            .WithBasics(household?.ExtraBasics ?? new HashSet<string>());
        var open = WeekPlan.OpenWeeks(clock.Now);
        // an ingredient can have left the catalogue
        var items = (await pantry.ListAsync(householdId, ct)).Where(i => catalogue.Find(i.IngredientId) is not null).ToList();

        var end = open[^1].Next();
        var weeks = items.Select(i => i.Since).OfType<IsoWeek>().Append(open[0]).Max(end.WeeksSince);
        var planned = await plans.ListBeforeAsync(householdId, end, weeks, ct);
        var byId = (await recipes.ListAsync([.. planned.SelectMany(p => p.Dishes).Select(d => d.RecipeId).Distinct()], ct))
            .Where(r => r.IsVisibleTo(householdId)).ToDictionary(r => r.Id);
        List<DishNeed> needs =
        [
            .. planned.SelectMany(p => p.Dishes.Where(d => !d.IsSkipped && byId.ContainsKey(d.RecipeId))
                .SelectMany(d => DishNeed.Of(p.Week, byId[d.RecipeId].IngredientsFor(d.Servings), catalogue))),
        ];
        return new HouseholdPantry(householdId, open, catalogue,
            [.. items.Select(i => new Stock(i, catalogue.Find(i.IngredientId)!, needs))], needs);
    }
}
