using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

/// <summary>Knows only mint.</summary>
internal sealed class InMemoryIngredientRepository : IIngredientRepository
{
    public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(
        new IngredientCatalogue([new Ingredient("mint", "Mint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce }]));
}
