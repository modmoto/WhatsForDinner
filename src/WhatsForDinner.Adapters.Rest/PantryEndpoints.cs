using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class PantryEndpoints
{
    /// <summary>Every change answers with the whole pantry.</summary>
    public static void MapPantry(this RouteGroupBuilder pantry)
    {
        pantry.MapGet("/", (CurrentHousehold current, GetPantry get, CancellationToken ct) =>
            ToDtoAsync(get, current, ct));

        pantry.MapPut("/{ingredientId}", async (string ingredientId, AmountDto body, CurrentHousehold current,
            ChangePantry change, GetPantry get, CancellationToken ct) =>
        {
            await change.CountAsync(current.Id, ingredientId, new Amount(body.Value, Unit.Of(body.Unit)), ct);
            return await ToDtoAsync(get, current, ct);
        });

        pantry.MapPut("/{ingredientId}/confirmed", async (string ingredientId, CurrentHousehold current,
            ChangePantry change, GetPantry get, CancellationToken ct) =>
        {
            await change.ConfirmAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, current, ct);
        });

        pantry.MapPut("/{ingredientId}/empty", async (string ingredientId, CurrentHousehold current,
            ChangePantry change, GetPantry get, CancellationToken ct) =>
        {
            await change.MarkEmptyAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, current, ct);
        });

        pantry.MapDelete("/{ingredientId}", async (string ingredientId, CurrentHousehold current, ChangePantry change,
            GetPantry get, CancellationToken ct) =>
        {
            await change.RemoveAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, current, ct);
        });
    }

    private static async Task<PantryDto> ToDtoAsync(GetPantry get, CurrentHousehold current, CancellationToken ct) =>
        new([.. (await get.ExecuteAsync(current.Id, ct)).Select(e => new PantryItemDto(
            e.Ingredient.Id, e.Ingredient.Name, ToDto(e.Rest), e.IsEstimate, e.State.ToString(), ToDto(e.Planned)))]);

    private static AmountDto? ToDto(Amount? amount) => amount is null ? null : new(amount.Value, amount.Unit.Code);
}
