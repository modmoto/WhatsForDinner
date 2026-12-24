using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

/// <summary>Finds ingredients by name or alias, as typed in the profile.</summary>
public static class IngredientSearch
{
    public const int Limit = 20;

    public static IReadOnlyList<IngredientChoiceDto> Find(IEnumerable<IngredientChoiceDto> ingredients, string query) =>
        [.. ingredients
            .Where(i => i.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                        || i.Aliases.Any(a => a.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
            .Take(Limit)];
}
