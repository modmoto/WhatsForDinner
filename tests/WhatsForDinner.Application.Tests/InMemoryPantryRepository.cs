using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;

namespace WhatsForDinner.Application.Tests;

internal sealed class InMemoryPantryRepository : IPantryRepository
{
    private readonly Dictionary<(Guid Household, string Ingredient), PantryItem> _items = [];

    public Task<IReadOnlyList<PantryItem>> ListAsync(Guid householdId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PantryItem>>(
            [.. _items.Where(i => i.Key.Household == householdId).Select(i => Copy(i.Value))]);

    public Task SaveAsync(PantryItem item, CancellationToken ct = default)
    {
        _items[(item.HouseholdId, item.IngredientId)] = Copy(item);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid householdId, string ingredientId, CancellationToken ct = default)
    {
        _items.Remove((householdId, ingredientId));
        return Task.CompletedTask;
    }

    // as a database does: changing a loaded item changes nothing stored
    private static PantryItem Copy(PantryItem i) =>
        PantryItem.Restore(i.HouseholdId, i.IngredientId, i.Unit, i.Counted, i.Additions);
}
