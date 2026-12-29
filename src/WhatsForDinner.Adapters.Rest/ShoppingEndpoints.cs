using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Prices;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Application.Shopping;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Rest;

internal static class ShoppingEndpoints
{
    /// <summary>Below a week.</summary>
    public static void MapShoppingList(this RouteGroupBuilder list)
    {
        list.MapGet("/", async (int year, int number, CurrentHousehold current, GetShoppingList get,
                HandOverToBasket basket, GetIngredientPictures pictures, RecipeFileLinks links, CancellationToken ct) =>
            await ResultAsync(basket, pictures, links,
                await get.ExecuteAsync(current.Id, new IsoWeek(year, number), ct), ct));

        // the key is in the body, because names of unknown ingredients can hold slashes
        list.MapPut("/ticks", async (int year, int number, ShoppingTickDto body, CurrentHousehold current,
                TickShoppingItem tick, HandOverToBasket basket, GetIngredientPictures pictures, RecipeFileLinks links,
                CancellationToken ct) =>
            await ResultAsync(basket, pictures, links,
                await tick.ExecuteAsync(current.Id, new IsoWeek(year, number), body.Key,
                    body.Tick is null ? null : Endpoints.Parse<TickState>(body.Tick, DomainError.TickUnknown), ct), ct));

        list.MapPut("/basics/{ingredientId}", async (int year, int number, string ingredientId,
                CurrentHousehold current, AddBasicToList add, HandOverToBasket basket, GetIngredientPictures pictures,
                RecipeFileLinks links, CancellationToken ct) =>
            await ResultAsync(basket, pictures, links,
                await add.ExecuteAsync(current.Id, new IsoWeek(year, number), ingredientId, ct), ct));

        list.MapGet("/prices", async (int year, int number, CurrentHousehold current, GetPriceComparison get,
                CancellationToken ct) =>
            PricesResult(await get.ExecuteAsync(current.Id, new IsoWeek(year, number), ct)));

        list.MapPost("/prices", async (int year, int number, CurrentHousehold current, RequestPriceComparison request,
                CancellationToken ct) =>
            PricesResult(await request.ExecuteAsync(current.Id, new IsoWeek(year, number), ct)));

        list.MapPost("/basket-sent", async (int year, int number, CurrentHousehold current, HandOverToBasket basket,
                CancellationToken ct) =>
            await basket.MarkSentAsync(current.Id, new IsoWeek(year, number), ct)
                ? Results.NoContent()
                : Results.NotFound());
    }

    private static IResult PricesResult(PriceView? view) =>
        view is null
            ? Results.NotFound()
            : Results.Ok(new PriceComparisonDto(view.Run?.RequestedAt, view.IsRunning,
                [.. (view.Run?.FailedShops ?? []).Select(s => s.ToString())],
                [
                    .. view.Comparison.Items.Select(i => new ItemPriceDto(i.Key, i.Name,
                    [
                        .. i.Quotes.Select(q => new QuoteDto(q.Shop.ToString(), q.Product.Name, q.Product.Price, q.Packs,
                            q.Cost)),
                    ])),
                ],
                [
                    .. view.Comparison.Shops.Select(s =>
                        new ShopTotalDto(s.Shop.ToString(), s.Sum, s.Priced, s.Missing)),
                ],
                view.Comparison.CheapestMix));

    private static async Task<IResult> ResultAsync(HandOverToBasket basket, GetIngredientPictures pictures,
        RecipeFileLinks links, ShoppingListView? view, CancellationToken ct) =>
        view is null
            ? Results.NotFound()
            : Results.Ok(ToDto(view, basket.FormFor(view), await pictures.ByIdAsync(links, ct)));

    private static ShoppingListDto ToDto(ShoppingListView view, BasketForm? basket, Func<string?, string?> picture)
    {
        ShoppingItemDto WithPicture(ShoppingItem item) => ToDto(item) with { PictureUrl = picture(item.Key) };

        ShoppingItemDto[] items = [.. view.List.Items.Where(i => !i.IsProbablyAtHome).Select(WithPicture)];
        ShoppingItemDto[] staples = [.. view.List.Items.Where(i => i.IsProbablyAtHome).Select(WithPicture)];
        return new ShoppingListDto(view.Week.Year, view.Week.Week, view.IsOver, items, staples,
            ShoppingText.For(items, staples),
            basket is null ? null : new BasketFormDto(basket.Action.AbsoluteUri, basket.Field, basket.Value),
            [.. view.Refill.Select(b => PantryEndpoints.ToDto(b) with { PictureUrl = picture(b.Ingredient.Id) })]);
    }

    internal static ShoppingItemDto ToDto(ShoppingItem item) => new(item.Key, item.Name, item.Aisle?.ToString(),
        [.. item.Amounts.Select(a => new AmountDto(a.Value, a.Unit.Code))], item.IsUsedToTaste, item.Tick?.ToString(),
        item.IsStockUp, item.IsLow);
}

/// <summary>The list as text to copy or share: one line per open item, the staples under their own heading.</summary>
internal static class ShoppingText
{
    private const string StaplesHeading = "Hast du wahrscheinlich:";

    public static string For(IEnumerable<ShoppingItemDto> items, IEnumerable<ShoppingItemDto> staples)
    {
        var open = string.Join('\n', Lines(items));
        var openStaples = string.Join('\n', Lines(staples));
        if (openStaples.Length == 0) return open;
        return (open.Length == 0 ? "" : $"{open}\n\n") + $"{StaplesHeading}\n{openStaples}";
    }

    private static IEnumerable<string> Lines(IEnumerable<ShoppingItemDto> items) =>
        items.Where(i => i.Tick is null)
            .Select(i => i.Amounts.Count == 0 ? i.Name : $"{i.Name}: {AmountTexts.Of(i.Amounts)}");
}
