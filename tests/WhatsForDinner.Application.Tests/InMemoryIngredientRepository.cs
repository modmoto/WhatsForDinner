using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

/// <summary>Knows mint, the staple oil and the basic rice.</summary>
internal sealed class InMemoryIngredientRepository : IIngredientRepository
{
    public Task<IngredientCatalogue> LoadAsync(CancellationToken ct = default) => Task.FromResult(
        new IngredientCatalogue(
        [
            new Ingredient("mint", "Mint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce },
            new Ingredient("spearmint", "Spearmint") { Kind = IngredientKind.Plant, Aisle = Aisle.Produce },
            new Ingredient("rice", "Rice")
            {
                Kind = IngredientKind.Plant, Aisle = Aisle.PastaAndGrains, IsBasic = true,
                Pack = new(500, Unit.Gram),
            },
            new Ingredient("oil", "Oil")
            {
                Kind = IngredientKind.Plant, Aisle = Aisle.SaucesAndOils, IsStaple = true,
                Pack = new(500, Unit.Milliliter), GramsPerMilliliter = 0.92m,
            },
        ]));
}
