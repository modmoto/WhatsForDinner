using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.IO;
using WhatsForDinner.Adapters.Pdf;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public sealed class BookletPrinterTests
{
    private static readonly IBookletPrinter Printer =
        new ServiceCollection().AddBookletPrinter().BuildServiceProvider().GetRequiredService<IBookletPrinter>();

    private static RecipeSheet Sheet(int steps = 1, string text = "Kochen.") => new(
        "Eigenes", "Größe", 30, 600, null, [2, 3, 4],
        [
            new SheetIngredient("Möhre", null, [true, true, true], [new Amount(1.5m, Unit.Piece), null, new Amount(3, Unit.Piece)]),
            new SheetIngredient("Salz", null, [true, true, true], [null, null, null]),
        ],
        [.. Enumerable.Repeat(new SheetStep("Los", text, null), steps)],
        ["Reibe"], [new Nutrient("Fett", 19.5m, "g")], [Allergen.Milk]);

    private static BookletDish Dish(string name, byte[]? pdf = null) =>
        new(Guid.NewGuid(), name, "Größe", 2, 30, 600, null, pdf ?? Printer.PrintRecipe(Sheet()));

    private static Booklet Of(params BookletDish[] dishes) => new([new BookletWeek(new IsoWeek(2026, 52), dishes)]);

    private static int Pages(byte[] pdf)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        return document.PageCount;
    }

    [Fact]
    public void A_recipe_is_a_landscape_sheet()
    {
        using var pdf = PdfReader.Open(new MemoryStream(Printer.PrintRecipe(Sheet())), PdfDocumentOpenMode.Import);
        Assert.Equal(2, pdf.PageCount);
        Assert.All(pdf.Pages.Cast<PdfSharp.Pdf.PdfPage>().ToList(), page => Assert.True(page.Width.Point > page.Height.Point));
    }

    [Fact]
    public void Many_long_steps_still_fit_on_the_sheet() =>
        Assert.Equal(2, Pages(Printer.PrintRecipe(Sheet(12, string.Concat(Enumerable.Repeat("Rühren. ", 120))))));

    [Fact]
    public void Every_recipe_starts_on_the_front_of_a_sheet()
    {
        // three pages
        var odd = Printer.Print(Of(Dish("A")));
        var shared = Dish("Drei Seiten", odd);
        var booklet = Printer.Print(new Booklet(
        [
            new BookletWeek(new IsoWeek(2026, 52), [shared, Dish("Eigenes")]),
            new BookletWeek(new IsoWeek(2026, 53), [shared]),
        ]));

        // cover, blank, the four pages of the first once, two of the other
        Assert.Equal(4, Pages(odd));
        Assert.Equal(8, Pages(booklet));
    }

    [Fact]
    public void A_week_without_dishes_is_only_the_cover() => Assert.Equal(1, Pages(Printer.Print(Of())));
}
