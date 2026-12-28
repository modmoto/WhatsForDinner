using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class PantryEndpoints
{
    /// <summary>Every change answers with the whole pantry.</summary>
    public static void MapPantry(this RouteGroupBuilder pantry)
    {
        pantry.MapGet("/", (CurrentHousehold current, GetPantry get, GetIngredientPictures pictures,
            RecipeFileLinks links, GetMerges merges, CancellationToken ct) => ToDtoAsync(get, merges, pictures, links, current, ct));

        pantry.MapGet("/basics", (CurrentHousehold current, GetBasics get, HandOverToBasket shop, IClock clock,
            GetIngredientPictures pictures, RecipeFileLinks links, CancellationToken ct) =>
            ToBasicsAsync(get, shop, clock, pictures, links, current, ct));

        pantry.MapGet("/spices", async (CurrentHousehold current, GetSpiceRack get, GetIngredientPictures pictures,
            RecipeFileLinks links, CancellationToken ct) =>
        {
            var picture = await pictures.ByIdAsync(links, ct);
            var rack = await get.ExecuteAsync(current.Id, ct);
            return new SpiceRackDto(
                [.. rack.Mixes.Select(m => new SpiceMixDto(m.Id, m.Name, m.Uses, m.IsSubstitute,
                    [.. m.Parts.Select(p => new SpicePartDto(p.Id, p.Name, p.IsAtHome, picture(p.Id)))], picture(m.Id)))],
                [.. rack.Spices.Select(s => new SpiceDto(s.Ingredient.Id, s.Ingredient.Name, s.Uses,
                    s.State?.ToString() ?? (s.IsUsedUp ? nameof(PantryState.Empty) : null), ToDto(s.Rest),
                    ToDto(s.Ingredient.Pack), s.IsWantedBasic, picture(s.Ingredient.Id)))]);
        });

        pantry.MapPut("/basics/{ingredientId}", async (string ingredientId, KeepBasicDto body,
            CurrentHousehold current, ChangeBasics change, GetBasics get, HandOverToBasket shop, IClock clock,
            GetIngredientPictures pictures, RecipeFileLinks links, CancellationToken ct) =>
        {
            await change.KeepAsync(current.Id, ingredientId, body.IsWanted, ct);
            return await ToBasicsAsync(get, shop, clock, pictures, links, current, ct);
        });

        pantry.MapPut("/basics/{ingredientId}/at-home", async (string ingredientId, CurrentHousehold current,
            ChangeBasics change, GetBasics get, HandOverToBasket shop, IClock clock, GetIngredientPictures pictures,
            RecipeFileLinks links, CancellationToken ct) =>
        {
            await change.HaveAsync(current.Id, ingredientId, ct);
            return await ToBasicsAsync(get, shop, clock, pictures, links, current, ct);
        });

        pantry.MapPut("/{ingredientId}", async (string ingredientId, AmountDto body, CurrentHousehold current,
            ChangePantry change, GetPantry get, GetIngredientPictures pictures, RecipeFileLinks links, GetMerges merges, CancellationToken ct) =>
        {
            await change.CountAsync(current.Id, ingredientId, new Amount(body.Value, Unit.Of(body.Unit)), ct);
            return await ToDtoAsync(get, merges, pictures, links, current, ct);
        });

        pantry.MapPut("/{ingredientId}/confirmed", async (string ingredientId, CurrentHousehold current,
            ChangePantry change, GetPantry get, GetIngredientPictures pictures, RecipeFileLinks links, GetMerges merges, CancellationToken ct) =>
        {
            await change.ConfirmAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, merges, pictures, links, current, ct);
        });

        pantry.MapPut("/{ingredientId}/empty", async (string ingredientId, CurrentHousehold current,
            ChangePantry change, GetPantry get, GetIngredientPictures pictures, RecipeFileLinks links, GetMerges merges, CancellationToken ct) =>
        {
            await change.MarkEmptyAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, merges, pictures, links, current, ct);
        });

        pantry.MapDelete("/{ingredientId}", async (string ingredientId, CurrentHousehold current, ChangePantry change,
            GetPantry get, GetIngredientPictures pictures, RecipeFileLinks links, GetMerges merges, CancellationToken ct) =>
        {
            await change.RemoveAsync(current.Id, ingredientId, ct);
            return await ToDtoAsync(get, merges, pictures, links, current, ct);
        });
    }

    private static async Task<PantryDto> ToDtoAsync(GetPantry get, GetMerges merges, GetIngredientPictures pictures,
        RecipeFileLinks links, CurrentHousehold current, CancellationToken ct)
    {
        var picture = await pictures.ByIdAsync(links, ct);
        return new([.. (await get.ExecuteAsync(current.Id, ct)).OrderBy(e => e.Ingredient.Aisle).Select(e =>
            new PantryItemDto(e.Ingredient.Id, e.Ingredient.Name, ToDto(e.Rest), e.IsEstimate, e.State.ToString(),
                ToDto(e.Planned), e.Ingredient.Aisle.ToString(), picture(e.Ingredient.Id)))],
            [.. (await merges.ExecuteAsync(current.Id, ct)).Select(m => m.Source.Id)]);
    }

    private static async Task<BasicsDto> ToBasicsAsync(
        GetBasics get, HandOverToBasket shop, IClock clock, GetIngredientPictures pictures, RecipeFileLinks links,
        CurrentHousehold current, CancellationToken ct)
    {
        var picture = await pictures.ByIdAsync(links, ct);
        var basics = await get.ExecuteAsync(current.Id, ct);
        var toBuy = GetBasics.ToBuy(basics);
        var basket = shop.FormFor(IsoWeek.Of(clock.Now), toBuy);
        return new BasicsDto([.. basics.Select(b => ToDto(b) with { PictureUrl = picture(b.Ingredient.Id) })],
            ShoppingText.For([.. toBuy.Select(ShoppingEndpoints.ToDto)], []),
            basket is null ? null : new BasketFormDto(basket.Action.AbsoluteUri, basket.Field, basket.Value));
    }

    internal static BasicDto ToDto(Basic basic) => new(basic.Ingredient.Id, basic.Ingredient.Name,
        basic.Ingredient.Aisle.ToString(), ToDto(basic.Ingredient.Pack)!, basic.State.ToString(), basic.IsWanted);

    private static AmountDto? ToDto(Amount? amount) => amount is null ? null : new(amount.Value, amount.Unit.Code);
}
