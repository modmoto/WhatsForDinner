using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Web.Services;

/// <summary>The ingredients chosen in the address, and how to name them.</summary>
public static class IngredientSelection
{
    public static string? With(string? chosen, string key) =>
        string.Join(',', IngredientFilter.Parse(chosen).Append(key).Distinct());

    public static string? Without(string? chosen, string key) =>
        IngredientFilter.Parse(chosen).Where(k => k != key).ToArray() is { Length: > 0 } rest
            ? string.Join(',', rest)
            : null;

    public static string Label(string key, IReadOnlyList<IngredientChoiceDto> choices) =>
        key.StartsWith(IngredientFilter.GroupPrefix)
            ? $"{key[IngredientFilter.GroupPrefix.Length..]} (alle)"
            : choices.FirstOrDefault(c => c.Id == key)?.Name ?? key;
}
