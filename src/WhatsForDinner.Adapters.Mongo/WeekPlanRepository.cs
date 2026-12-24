using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class WeekPlanDoc
{
    /// <summary>Household and ISO week, so there is one plan for both.</summary>
    public string Id { get; set; } = "";

    public Guid HouseholdId { get; set; }
    public int Year { get; set; }
    public int Week { get; set; }
    public List<DishWish> Mix { get; set; } = [];
    public bool HasOwnMix { get; set; }
    public List<Guid> Proposals { get; set; } = [];
    public List<PlannedDishDoc> Dishes { get; set; } = [];
    public List<DishWish> UnfilledWishes { get; set; } = [];
    public string Basis { get; set; } = "";
}

internal sealed class PlannedDishDoc
{
    public Guid RecipeId { get; set; }
    public int Servings { get; set; }
    public bool IsChosen { get; set; }
    public bool IsSkipped { get; set; }
}

internal sealed class WeekPlanRepository(MongoContext context) : IWeekPlanRepository
{
    public async Task<WeekPlan?> FindAsync(Guid householdId, IsoWeek week, CancellationToken ct = default)
    {
        var id = IdOf(householdId, week);
        var doc = await context.WeekPlans.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<WeekPlan>> ListBeforeAsync(
        Guid householdId, IsoWeek week, int count, CancellationToken ct = default)
    {
        var (year, number) = (week.Year, week.Week);
        var docs = await context.WeekPlans
            .Find(d => d.HouseholdId == householdId && (d.Year < year || (d.Year == year && d.Week < number)))
            .SortByDescending(d => d.Year).ThenByDescending(d => d.Week)
            .Limit(count)
            .ToListAsync(ct);
        return [.. docs.Select(ToDomain)];
    }

    public Task SaveAsync(WeekPlan plan, CancellationToken ct = default)
    {
        var doc = new WeekPlanDoc
        {
            Id = IdOf(plan.HouseholdId, plan.Week),
            HouseholdId = plan.HouseholdId,
            Year = plan.Week.Year,
            Week = plan.Week.Week,
            Mix = [.. plan.Mix],
            HasOwnMix = plan.HasOwnMix,
            Proposals = [.. plan.Proposals],
            Dishes =
            [
                .. plan.Dishes.Select(d => new PlannedDishDoc
                    { RecipeId = d.RecipeId, Servings = d.Servings, IsChosen = d.IsChosen, IsSkipped = d.IsSkipped }),
            ],
            UnfilledWishes = [.. plan.UnfilledWishes],
            Basis = plan.Basis,
        };
        return context.WeekPlans.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }

    private static string IdOf(Guid householdId, IsoWeek week) => $"{householdId:N}/{week}";

    private static WeekPlan ToDomain(WeekPlanDoc d) => WeekPlan.Restore(
        d.HouseholdId, new IsoWeek(d.Year, d.Week), DishWishes.Known(d.Mix), d.HasOwnMix, d.Proposals,
        [.. d.Dishes.Select(x => new PlannedDish(x.RecipeId, x.Servings) { IsChosen = x.IsChosen, IsSkipped = x.IsSkipped })],
        DishWishes.Known(d.UnfilledWishes), d.Basis);
}
