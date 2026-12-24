using WhatsForDinner.Application.Ports;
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
                HandOverToBasket basket, CancellationToken ct) =>
            Result(basket, await get.ExecuteAsync(current.Id, new IsoWeek(year, number), ct)));

        // the key is in the body, because names of unknown ingredients can hold slashes
        list.MapPut("/ticks", async (int year, int number, ShoppingTickDto body, CurrentHousehold current,
                TickShoppingItem tick, HandOverToBasket basket, CancellationToken ct) =>
            Result(basket, await tick.ExecuteAsync(current.Id, new IsoWeek(year, number), body.Key,
                body.Tick is null ? null : Endpoints.Parse<TickState>(body.Tick, DomainError.TickUnknown), ct)));

        list.MapPost("/note-sent", async (int year, int number, NoteSentDto body, CurrentHousehold current,
                MarkSentToNote mark, HandOverToBasket basket, CancellationToken ct) =>
            Result(basket, await mark.ExecuteAsync(current.Id, new IsoWeek(year, number),
                body.Lines.GroupBy(l => l.Key).ToDictionary(g => g.Key,
                    g => (IReadOnlyList<Amount>)
                        [.. g.SelectMany(l => l.Amounts).Select(a => new Amount(a.Value, Unit.Of(a.Unit)))]),
                ct)));

        list.MapPost("/basket-sent", async (int year, int number, CurrentHousehold current, HandOverToBasket basket,
                CancellationToken ct) =>
            await basket.MarkSentAsync(current.Id, new IsoWeek(year, number), ct)
                ? Results.NoContent()
                : Results.NotFound());
    }

    private static IResult Result(HandOverToBasket basket, ShoppingListView? view) =>
        view is null ? Results.NotFound() : Results.Ok(ToDto(view, basket.FormFor(view)));

    private static ShoppingListDto ToDto(ShoppingListView view, BasketForm? basket)
    {
        ShoppingItemDto[] items = [.. view.List.Items.Where(i => !i.IsProbablyAtHome).Select(ToDto)];
        ShoppingItemDto[] staples = [.. view.List.Items.Where(i => i.IsProbablyAtHome).Select(ToDto)];
        return new ShoppingListDto(view.Week.Year, view.Week.Week, view.IsOver, items, staples,
            ShoppingText.For(items, staples), ToNote(view, [.. items, .. staples]),
            basket is null ? null : new BasketFormDto(basket.Action.AbsoluteUri, basket.Field, basket.Value));
    }

    private static NoteDto ToNote(ShoppingListView view, IEnumerable<ShoppingItemDto> all)
    {
        var lines = view.NotInNote;
        // as on the page: what is probably at home comes last
        var text = ShoppingText.ForNote(lines.OrderBy(l => l.Item.IsProbablyAtHome).Select(l => ToDto(l.Item)),
            lines.Where(l => l.IsMore).Select(l => l.Item.Key).ToHashSet());
        return new NoteDto(text, view.Sent.Count > 0,
            [.. all.Where(i => i.Tick is null).Select(i => new NoteLineDto(i.Key, i.Amounts))],
            ShoppingText.ForNote(all));
    }

    private static ShoppingItemDto ToDto(ShoppingItem item) => new(item.Key, item.Name, item.Aisle?.ToString(),
        [.. item.Amounts.Select(a => new AmountDto(a.Value, a.Unit.Code))], item.IsUsedToTaste, item.Tick?.ToString(),
        item.IsStockUp, item.IsLow);
}

/// <summary>
/// The list as text: one line per open item. More: keys of items whose amounts come on top of an earlier line.
/// </summary>
internal static class ShoppingText
{
    private const string StaplesHeading = "Hast du wahrscheinlich:";

    /// <summary>Every line becomes a checklist item of the note, so there are no headings and no empty lines.</summary>
    public static string ForNote(IEnumerable<ShoppingItemDto> items, IReadOnlySet<string>? more = null) =>
        string.Join('\n', Lines(items, more));

    /// <summary>To copy or share, with the staples under their own heading.</summary>
    public static string For(IEnumerable<ShoppingItemDto> items, IEnumerable<ShoppingItemDto> staples)
    {
        var open = string.Join('\n', Lines(items));
        var openStaples = string.Join('\n', Lines(staples));
        if (openStaples.Length == 0) return open;
        return (open.Length == 0 ? "" : $"{open}\n\n") + $"{StaplesHeading}\n{openStaples}";
    }

    private static IEnumerable<string> Lines(IEnumerable<ShoppingItemDto> items, IReadOnlySet<string>? more = null) =>
        items.Where(i => i.Tick is null)
            .Select(i => (i.Amounts.Count == 0 ? i.Name : $"{i.Name}: {AmountTexts.Of(i.Amounts)}")
                + (more?.Contains(i.Key) == true ? " zusätzlich" : ""));
}
