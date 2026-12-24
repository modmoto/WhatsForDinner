using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.IO;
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

    private static int Pages(byte[] pdf)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        return document.PageCount;
    }

    [Fact]
    public void Every_recipe_starts_on_the_front_of_a_sheet()
    {
        var card = Printer.Print(Of(Dish("Karte A"), Dish("Karte B")));
        // cover, blank, A, blank, B
        Assert.Equal(5, Pages(card));

        var shared = Dish("Mit Karte", card);
        var booklet = Printer.Print(new Booklet(
        [
            new BookletWeek(new IsoWeek(2026, 52), [shared, Dish("Eigenes")]),
            new BookletWeek(new IsoWeek(2026, 53), [shared]),
        ]));

        // cover, blank, the card's five pages once, blank, one own page
        Assert.Equal(9, Pages(booklet));
    }

    [Fact]
    public void A_week_without_dishes_is_only_the_cover() => Assert.Equal(1, Pages(Printer.Print(Of())));
}
