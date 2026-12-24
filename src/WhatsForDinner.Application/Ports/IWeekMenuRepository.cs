using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface IWeekMenuRepository
{
    Task<IReadOnlyList<WeekMenu>> AllAsync(CancellationToken ct = default);

    Task<WeekMenu?> FindAsync(IsoWeek week, CancellationToken ct = default);

    /// <summary>Replaces the menu of that week.</summary>
    Task SaveAsync(WeekMenu menu, CancellationToken ct = default);
}
