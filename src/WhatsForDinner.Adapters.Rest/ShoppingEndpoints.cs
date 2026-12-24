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
                CancellationToken ct) =>
            Result(await get.ExecuteAsync(current.Id, new IsoWeek(year, number), ct)));

        // the key is in the body, because names of unknown ingredients can hold slashes
        list.MapPut("/ticks", async (int year, int number, ShoppingTickDto body, CurrentHousehold current,
                TickShoppingItem tick, CancellationToken ct) =>
            Result(await tick.ExecuteAsync(current.Id, new IsoWeek(year, number), body.Key,
                body.Tick is null ? null : Endpoints.Parse<TickState>(body.Tick, DomainError.TickUnknown), ct)));
    }

    private static IResult Result(ShoppingListView? view) =>
        view is null ? Results.NotFound() : Results.Ok(ToDto(view));

    private static ShoppingListDto ToDto(ShoppingListView view)
    {
        ShoppingItemDto[] items = [.. view.List.Items.Where(i => !i.IsStaple).Select(ToDto)];
        ShoppingItemDto[] staples = [.. view.List.Items.Where(i => i.IsStaple).Select(ToDto)];
        return new ShoppingListDto(view.Week.Year, view.Week.Week, view.IsOver, items, staples,
            ShoppingText.For(items, staples));
    }

    private static ShoppingItemDto ToDto(ShoppingItem item) => new(item.Key, item.Name, item.Aisle?.ToString(),
        [.. item.Amounts.Select(a => new AmountDto(a.Value, a.Unit.Code))], item.IsUsedToTaste, item.Tick?.ToString());
}

/// <summary>The list as text to paste into a note: one line per open item.</summary>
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
