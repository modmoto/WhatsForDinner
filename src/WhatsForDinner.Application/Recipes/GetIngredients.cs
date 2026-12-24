using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>All ingredients of the catalogue by name, to choose from.</summary>
public sealed class GetIngredients(IIngredientRepository ingredients)
{
    public async Task<IReadOnlyList<Ingredient>> ExecuteAsync(CancellationToken ct = default) =>
        [.. (await ingredients.LoadAsync(ct)).All.OrderBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase)];
}
