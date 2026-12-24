using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface IWeekPlanRepository
{
    Task<WeekPlan?> FindAsync(Guid householdId, IsoWeek week, CancellationToken ct = default);

    /// <summary>The household's latest plans of weeks before the given one, in no order.</summary>
    Task<IReadOnlyList<WeekPlan>> ListBeforeAsync(
        Guid householdId, IsoWeek week, int count, CancellationToken ct = default);

    /// <summary>Replaces the household's plan of that week.</summary>
    Task SaveAsync(WeekPlan plan, CancellationToken ct = default);
}
