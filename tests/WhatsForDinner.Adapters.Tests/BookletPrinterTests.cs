using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Adapters.Pdf;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public sealed class BookletPrinterTests
{
    private static readonly IBookletPrinter Printer =
        new ServiceCollection().AddBookletPrinter().BuildServiceProvider().GetRequiredService<IBookletPrinter>();

    private static BookletDish Dish(string name, byte[]? card = null) => new(
        Guid.NewGuid(), name, "Größe", 2, 30, 600, null, card,
        [new ScaledIngredient("Möhre", new Amount(1.5m, Unit.Piece)), new ScaledIngredient("Salz", null)], ["Kochen."]);

    private static Booklet Of(params BookletDish[] dishes) => new([new BookletWeek(new IsoWeek(2026, 52), dishes)]);

    // the page objects are not compressed
    private static int Pages(byte[] pdf) =>
        System.Text.RegularExpressions.Regex.Count(System.Text.Encoding.Latin1.GetString(pdf), @"/Type\s*/Page\b");

    [Fact]
    public void Cover_cards_and_own_pages_follow_each_other()
    {
        var card = Printer.Print(Of(Dish("Karte A"), Dish("Karte B")));
        Assert.Equal(3, Pages(card));

        var shared = Dish("Mit Karte", card);
        var booklet = Printer.Print(new Booklet(
        [
            new BookletWeek(new IsoWeek(2026, 52), [shared, Dish("Eigenes")]),
            new BookletWeek(new IsoWeek(2026, 53), [shared]),
        ]));

        // cover, the card's three pages once, one own page
        Assert.Equal(5, Pages(booklet));
    }

    [Fact]
    public void A_week_without_dishes_is_only_the_cover() => Assert.Equal(1, Pages(Printer.Print(Of())));
}
