namespace WhatsForDinner.Web.Services;

/// <summary>How this device shows lists of recipes, and which recipe a list was last opened at.</summary>
public sealed class RecipeView(Preferences store)
{
    private const string Key = "singleRecipes";

    private readonly Dictionary<string, Guid> _opened = [];

    /// <summary>One recipe at a time instead of a grid; null: not loaded yet.</summary>
    public bool? IsSingle { get; private set; }

    public async Task LoadAsync() => IsSingle ??= await store.GetAsync(Key);

    public Task ToggleAsync()
    {
        IsSingle = IsSingle != true;
        return store.SetAsync(Key, IsSingle.Value);
    }

    public Guid? OpenedIn(string list) => _opened.TryGetValue(list, out var recipe) ? recipe : null;

    public void Open(string list, Guid recipe) => _opened[list] = recipe;
}
