using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Application.Recipes;

/// <summary>A name in a number of recipes. MissingParts: what the catalogue lacks, only a part of it for "A/B".</summary>
public sealed record UnknownIngredient(string Name, IReadOnlyList<string> MissingParts, int Recipes);

/// <summary>Names: how many different ones the recipes use, the unknown ones included.</summary>
public sealed record UnknownIngredients(int Names, IReadOnlyList<UnknownIngredient> Unknown);

/// <summary>The names in recipes that the catalogue still lacks, the most used first.</summary>
public sealed class GetUnknownIngredients(IRecipeRepository recipes, IIngredientRepository ingredients)
{
    public async Task<UnknownIngredients> ExecuteAsync(CancellationToken ct = default)
    {
        var catalogue = await ingredients.LoadAsync(ct);
        var names = await recipes.IngredientNamesAsync(ct);
        return new UnknownIngredients(names.Count,
        [
            .. names
                .Select(n => new UnknownIngredient(n.Name, catalogue.Match(n.Name).UnknownParts, n.Recipes))
                .Where(n => n.MissingParts.Count > 0)
                .OrderByDescending(n => n.Recipes)
                .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase),
        ]);
    }
}
