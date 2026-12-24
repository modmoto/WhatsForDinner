using System.Text.Json;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

public sealed record SavedShoppingList(DateTimeOffset At, ShoppingListDto List)
{
    public WeekDto Week => new(List.Year, List.Week);
}

/// <summary>
/// The lists last seen on this device, to read them in a shop without reception. Two, for this week and the next.
/// </summary>
public sealed class ShoppingCache(Preferences store)
{
    private const string Key = "shoppingLists";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The one seen last first.</summary>
    public async Task<IReadOnlyList<SavedShoppingList>> ListsAsync()
    {
        try { return JsonSerializer.Deserialize<SavedShoppingList[]>(await store.GetStringAsync(Key) ?? "[]", Json) ?? []; }
        catch (JsonException) { return []; }
    }

    public async Task SaveAsync(ShoppingListDto list)
    {
        var saved = new SavedShoppingList(DateTimeOffset.Now, list);
        var others = (await ListsAsync()).Where(l => l.Week != saved.Week);
        await store.SetStringAsync(Key, JsonSerializer.Serialize(others.Prepend(saved).Take(2), Json));
    }

    public Task ClearAsync() => store.SetStringAsync(Key, "[]");
}
