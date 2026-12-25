namespace WhatsForDinner.Domain.Recipes;

/// <summary>An ingredient or a group of them to look for.</summary>
public sealed record FilterChoice(string Key, string Name, IReadOnlyList<string> Aliases);

/// <summary>Narrows recipes to those with all wanted ingredients; written as keys separated by commas.</summary>
public static class IngredientFilter
{
    public const string GroupPrefix = "group:";

    public static string KeyOfGroup(string group) => GroupPrefix + group;

    public static IReadOnlyList<string> Parse(string? keys) =>
        (keys ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public static bool Matches(IReadOnlyList<string> wanted, IReadOnlyCollection<string> ofRecipe) =>
        wanted.All(ofRecipe.Contains);
}
