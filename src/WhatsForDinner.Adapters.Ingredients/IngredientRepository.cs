using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Ingredients;

internal sealed class IngredientRepository(IngredientCatalogue catalogue) : IIngredientRepository
{
    public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(catalogue);
}
