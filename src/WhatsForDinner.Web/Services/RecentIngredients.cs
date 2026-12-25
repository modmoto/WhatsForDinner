namespace WhatsForDinner.Web.Services;

/// <summary>The ingredients last looked for on this device, the latest first.</summary>
public sealed class RecentIngredients(Preferences store)
{
    private const string Key = "recent-ingredients";
    private const int Kept = 8;

    public async Task<IReadOnlyList<string>> GetAsync() =>
        (await store.GetStringAsync(Key))?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];

    public async Task AddAsync(string ingredient) => await store.SetStringAsync(Key,
        string.Join(',', (await GetAsync()).Where(i => i != ingredient).Prepend(ingredient).Take(Kept)));
}
