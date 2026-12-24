using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface IIngredientRepository
{
    Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default);
}
