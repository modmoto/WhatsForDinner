using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

/// <summary>Knows mint and the staple oil.</summary>
internal sealed class InMemoryIngredientRepository : IIngredientRepository
{
    public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(
        new IngredientCatalogue(
        [
            new Ingredient("mint", "Mint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce },
            new Ingredient("oil", "Oil")
            {
                Kind = IngredientKind.Plant, Aisle = Aisle.SaucesAndOils, IsStaple = true,
                Pack = new(500, Unit.Milliliter), GramsPerMilliliter = 0.92m,
            },
        ]));
}
