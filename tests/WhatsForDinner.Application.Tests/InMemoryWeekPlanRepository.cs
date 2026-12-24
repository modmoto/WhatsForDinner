using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryWeekPlanRepository : IWeekPlanRepository
{
    private readonly Dictionary<(Guid, IsoWeek), WeekPlan> _plans = [];

    public int Saves { get; private set; }

    public Task<WeekPlan?> FindAsync(Guid householdId, IsoWeek week, CancellationToken ct = default) =>
        Task.FromResult(Copy(_plans.GetValueOrDefault((householdId, week))));

    public Task<IReadOnlyList<WeekPlan>> ListBeforeAsync(
        Guid householdId, IsoWeek week, int count, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WeekPlan>>(
        [
            .. _plans.Values.Where(p => p.HouseholdId == householdId && week.WeeksSince(p.Week) > 0)
                .OrderBy(p => week.WeeksSince(p.Week)).Take(count).Select(p => Copy(p)!),
        ]);

    public Task SaveAsync(WeekPlan plan, CancellationToken ct = default)
    {
        Saves++;
        _plans[(plan.HouseholdId, plan.Week)] = Copy(plan)!;
        return Task.CompletedTask;
    }

    // as a database does: changing a loaded plan changes nothing stored
    private static WeekPlan? Copy(WeekPlan? p) => p is null
        ? null
        : WeekPlan.Restore(p.HouseholdId, p.Week, p.Mix, p.HasOwnMix, p.Proposals, p.Dishes, p.UnfilledWishes,
            p.Basis);
}
