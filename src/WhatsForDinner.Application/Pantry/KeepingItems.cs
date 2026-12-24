using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Pantry;

namespace WhatsForDinner.Application.Pantry;

internal static class KeepingItems
{
    /// <summary>Stores the item, or removes it if nothing is known about it any more.</summary>
    public static Task KeepAsync(this IPantryRepository pantry, PantryItem item, CancellationToken ct) =>
        item.IsUnknown
            ? pantry.RemoveAsync(item.HouseholdId, item.IngredientId, ct)
            : pantry.SaveAsync(item, ct);
}
