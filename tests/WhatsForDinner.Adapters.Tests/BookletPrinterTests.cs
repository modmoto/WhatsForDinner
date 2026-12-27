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

    private static BookletDish Dish(string name, byte[]? card = null, int steps = 1, string text = "Kochen.") => new(
        Guid.NewGuid(), name, "Größe", 2, 30, 600, null, card, [2, 3, 4],
        [
            new BookletIngredient("Möhre", null, [new Amount(1.5m, Unit.Piece), null, new Amount(3, Unit.Piece)]),
            new BookletIngredient("Salz", null, [null, null, null]),
        ],
        [.. Enumerable.Repeat(new BookletStep("Los", text, null), steps)],
        ["Reibe"], [new Nutrient("Fett", 19.5m, "g")], [Allergen.Milk]);

    private static Booklet Of(params BookletDish[] dishes) => new([new BookletWeek(new IsoWeek(2026, 52), dishes)]);

    private static int Pages(byte[] pdf)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        return document.PageCount;
    }

    [Fact]
    public void A_recipe_without_a_card_is_a_landscape_sheet()
    {
        using var pdf = PdfReader.Open(new MemoryStream(Printer.PrintRecipe(Dish("Eigenes"))), PdfDocumentOpenMode.Import);
        Assert.Equal(2, pdf.PageCount);
        Assert.All(pdf.Pages.Cast<PdfSharp.Pdf.PdfPage>().ToList(), page => Assert.True(page.Width.Point > page.Height.Point));
    }

    [Fact]
    public void Many_long_steps_still_fit_on_the_sheet() =>
        Assert.Equal(2, Pages(Printer.PrintRecipe(Dish("Lang", steps: 12, text: string.Concat(Enumerable.Repeat("Rühren. ", 120))))));

    [Fact]
    public void Every_recipe_starts_on_the_front_of_a_sheet()
    {
        var card = Printer.Print(Of(Dish("Karte A"), Dish("Karte B")));
        // cover, blank, A twice, B twice
        Assert.Equal(6, Pages(card));

        var shared = Dish("Mit Karte", card);
        var booklet = Printer.Print(new Booklet(
        [
            new BookletWeek(new IsoWeek(2026, 52), [shared, Dish("Eigenes")]),
            new BookletWeek(new IsoWeek(2026, 53), [shared]),
        ]));

        // cover, blank, the card's six pages once, two own pages
        Assert.Equal(10, Pages(booklet));
    }

    [Fact]
    public void A_week_without_dishes_is_only_the_cover() => Assert.Equal(1, Pages(Printer.Print(Of())));
}
