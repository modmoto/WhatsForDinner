using System.Globalization;
using PdfSharp;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using QuestPDF;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Pdf;

/// <summary>Recipes are laid out like HelloFresh's cards. A recipe on the plan of two weeks is printed once.</summary>
internal sealed class BookletPrinter : IBookletPrinter
{
    private const string Radish = "#c8184f";
    private const string Ink = "#231a29";
    private const string Muted = "#6b6272";
    private const string Zebra = "#faf0f3";
    private const string Display = "Nunito";

    private static readonly string Logo = LoadLogo();
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    static BookletPrinter()
    {
        Settings.License = LicenseType.Community;
        foreach (var font in new[] { "Inter-Regular", "Inter-Bold", "Nunito-Bold", "Nunito-ExtraBold" })
        {
            using var stream = typeof(BookletPrinter).Assembly.GetManifestResourceStream($"{font}.ttf")!;
            FontManager.RegisterFontFromStream(stream);
        }
    }

    public byte[] Print(Booklet booklet)
    {
        using var pdf = new PdfDocument();
        Append(pdf, Cover(booklet));
        foreach (var dish in booklet.Weeks.SelectMany(w => w.Dishes).DistinctBy(d => d.RecipeId))
        {
            // printed on both sides, every recipe starts on a sheet of its own
            if (pdf.PageCount % 2 != 0) Blank(pdf);
            Append(pdf, dish.Pdf);
        }

        var bytes = new MemoryStream();
        pdf.Save(bytes);
        return bytes.ToArray();
    }

    private static void Blank(PdfDocument pdf)
    {
        var page = pdf.AddPage();
        page.Size = PdfSharp.PageSize.A4;
        page.Orientation = PageOrientation.Landscape;
    }

    private static void Append(PdfDocument pdf, byte[] part)
    {
        using var source = PdfReader.Open(new MemoryStream(part), PdfDocumentOpenMode.Import);
        foreach (var page in source.Pages) pdf.AddPage(page);
    }

    private static byte[] Cover(Booklet booklet) => Document.Create(document => document.Page(page =>
    {
        Style(page);
        page.Header().PaddingBottom(24).Column(header =>
        {
            header.Item().Element(Brand);
            header.Item().Text("Unser Kochplan").FontSize(16).FontColor(Muted);
        });
        page.Content().Column(content =>
        {
            content.Spacing(10);
            foreach (var week in booklet.Weeks)
            {
                var monday = ISOWeek.ToDateTime(week.Week.Year, week.Week.Week, DayOfWeek.Monday);
                content.Item().PaddingTop(10).BorderBottom(2).BorderColor(Radish).PaddingBottom(4)
                    .Text($"KW {week.Week.Week} · {monday.ToString("d. MMMM", German)} – "
                          + monday.AddDays(6).ToString("d. MMMM yyyy", German))
                    .FontFamily(Display).FontSize(15).Bold();
                if (week.Dishes.Count == 0) content.Item().Text("Keine Gerichte geplant.").FontColor(Muted);
                foreach (var dish in week.Dishes)
                    content.Item().ShowEntire().Row(row =>
                    {
                        row.Spacing(14);
                        var picture = row.ConstantItem(110).Height(74);
                        if (dish.Picture is not null) picture.Image(dish.Picture).FitArea();
                        row.RelativeItem().AlignMiddle().Column(text =>
                        {
                            text.Item().Text(dish.Name).FontFamily(Display).FontSize(14).Bold();
                            if (dish.Headline is not null) text.Item().Text(dish.Headline).FontColor(Muted);
                            text.Item().Text(Facts(dish.Servings, dish.Minutes, dish.Calories)).FontSize(9).FontColor(Muted);
                        });
                    });
            }
        });
    })).GeneratePdf();

    /// <summary>The dish and its ingredients on the front, amounts and steps on the back.</summary>
    public byte[] PrintRecipe(RecipeSheet sheet) => Document.Create(document =>
    {
        document.Page(page => Front(page, sheet));
        document.Page(page => Back(page, sheet));
    }).GeneratePdf();

    private static void Front(PageDescriptor page, RecipeSheet dish)
    {
        Style(page);
        page.Content().ScaleToFit().Column(content =>
        {
            content.Spacing(14);
            content.Item().Row(row =>
            {
                row.ConstantItem(230).Element(Brand);
                row.RelativeItem().Column(title =>
                {
                    title.Item().Text(dish.Name).FontFamily(Display).FontSize(22).Bold();
                    if (dish.Headline is not null) title.Item().Text(dish.Headline).FontFamily(Display).FontSize(13).Bold();
                    title.Item().PaddingTop(8).Text(Facts(null, dish.Minutes, dish.Calories)).FontSize(11);
                });
            });
            content.Item().Height(430).Row(row =>
            {
                row.Spacing(16);
                var picture = row.RelativeItem(1);
                if (dish.Picture is not null) picture.Image(dish.Picture).FitArea();
                row.ConstantItem(180).ScaleToFit().Column(list =>
                {
                    list.Spacing(8);
                    foreach (var pair in dish.Ingredients.Chunk(2))
                        list.Item().Row(cells =>
                        {
                            cells.Spacing(8);
                            foreach (var ingredient in pair)
                                cells.RelativeItem().Column(cell =>
                                {
                                    if (ingredient.Picture is not null)
                                        cell.Item().Height(44).AlignCenter().Image(ingredient.Picture).FitArea();
                                    cell.Item().Text(ingredient.Name).FontSize(8).AlignCenter();
                                });
                            if (pair.Length == 1) cells.RelativeItem();
                        });
                });
            });
        });
    }

    private static void Back(PageDescriptor page, RecipeSheet dish)
    {
        Style(page);
        page.Content().ScaleToFit().Row(row =>
        {
            row.ConstantItem(210).BorderRight(1.5f).BorderColor(Ink).PaddingRight(12).Column(side => Side(side, dish));
            row.RelativeItem().PaddingLeft(14).Column(steps =>
            {
                steps.Spacing(14);
                var number = 0;
                foreach (var three in dish.Steps.Chunk(3))
                    steps.Item().Row(cells =>
                    {
                        cells.Spacing(14);
                        foreach (var step in three) Step(cells.RelativeItem(), ++number, step);
                        for (var empty = three.Length; empty < 3; empty++) cells.RelativeItem();
                    });
                // HelloFresh often ends the last step with it
                if (dish.Steps.Count > 0 && !dish.Steps[^1].Text.Contains("Guten Appetit"))
                    steps.Item().Text("Guten Appetit!").Bold().FontColor(Radish);
            });
        });
    }

    private static void Side(ColumnDescriptor side, RecipeSheet dish)
    {
        side.Spacing(8);
        side.Item().Text("Los geht’s").FontFamily(Display).FontSize(24).Bold().FontColor(Radish);
        if (dish.Utensils.Count > 0)
            side.Item().Background(Radish).Padding(6).Column(box =>
            {
                box.Item().Text("Kochutensilien").FontFamily(Display).FontSize(12).Bold().FontColor(Colors.White);
                box.Item().Text(string.Join(", ", dish.Utensils)).FontSize(8).FontColor(Colors.White);
            });

        if (dish.Ingredients.Count > 0)
        {
            var (fewest, most) = (dish.ServingChoices[0], dish.ServingChoices[^1]);
            side.Item().Text($"Zutaten {fewest} – {most} Personen").FontFamily(Display).FontSize(13).Bold().FontColor(Radish);
            side.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn();
                    foreach (var _ in dish.ServingChoices) columns.ConstantColumn(40);
                });
                table.Cell().Background(Zebra);
                foreach (var servings in dish.ServingChoices)
                    table.Cell().Background(Zebra).AlignCenter().Text($"{servings}P").FontSize(8).Bold();
                for (var i = 0; i < dish.Ingredients.Count; i++)
                {
                    var (ingredient, background) = (dish.Ingredients[i], i % 2 == 0 ? "#ffffff" : Zebra);
                    table.Cell().Background(background).Padding(2).Text(ingredient.Name).FontSize(8);
                    if (ingredient.Amounts.All(a => a is null))
                    {
                        table.Cell().ColumnSpan((uint)dish.ServingChoices.Count).Background(background).Padding(2)
                            .AlignCenter().Text(AmountOf(null)).FontSize(8);
                        continue;
                    }

                    for (var choice = 0; choice < dish.ServingChoices.Count; choice++)
                    {
                        table.Cell().Background(background).Padding(2).AlignCenter()
                            .Text(ingredient.IsUsed[choice] ? AmountOf(ingredient.Amounts[choice]) : "–").FontSize(8);
                    }
                }
            });
        }

        if (dish.Nutrition.Count > 0)
        {
            side.Item().PaddingTop(6).Text("Durchschnittliche Nährwerte pro Portion")
                .FontFamily(Display).FontSize(13).Bold().FontColor(Radish);
            side.Item().Column(values =>
            {
                for (var i = 0; i < dish.Nutrition.Count; i++)
                {
                    var nutrient = dish.Nutrition[i];
                    values.Item().Background(i % 2 == 0 ? Zebra : "#ffffff").Padding(2).Row(line =>
                    {
                        line.RelativeItem().Text(nutrient.Name).FontSize(8);
                        line.AutoItem().Text($"{nutrient.Amount.ToString("0.#", German)} {nutrient.Unit}").FontSize(8);
                    });
                }
            });
        }

        if (dish.Allergens.Count > 0)
            side.Item().Text(text =>
            {
                text.DefaultTextStyle(t => t.FontSize(8));
                text.Span("Allergene: ").Bold();
                text.Span(string.Join(", ", dish.Allergens.Select(a => AllergenTexts.Of(a.ToString()))));
            });
    }

    private static void Step(IContainer cell, int number, SheetStep step) => cell.Column(column =>
    {
        column.Spacing(4);
        if (step.Picture is not null)
            column.Item().Height(115).Layers(layers =>
            {
                layers.PrimaryLayer().Image(step.Picture).FitArea();
                layers.Layer().AlignTop().AlignLeft().Width(22).Height(22).Background(Colors.White)
                    .AlignCenter().AlignMiddle().Text($"{number}").FontFamily(Display).FontSize(13).Bold().FontColor(Radish);
            });
        column.Item().Text(step.Title ?? $"Schritt {number}").FontFamily(Display).FontSize(13).Bold().FontColor(Radish);
        column.Item().Text(step.Text).FontSize(9);
    });

    // as high as the logo, else the name sinks to the middle of what stands beside it
    private static void Brand(IContainer container) => container.AlignTop().Height(46).Row(row =>
    {
        row.Spacing(8);
        row.ConstantItem(46).Height(46).Svg(Logo);
        row.AutoItem().AlignMiddle().Column(name =>
        {
            name.Item().AlignCenter().Text("Whats For").FontFamily(Display).FontSize(13).ExtraBold().LineHeight(0.9f);
            name.Item().Text("Dinner").FontFamily(Display).FontSize(27).ExtraBold().LineHeight(0.9f);
        });
    });

    private static string LoadLogo()
    {
        using var stream = typeof(BookletPrinter).Assembly.GetManifestResourceStream("logo.svg")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void Style(PageDescriptor page)
    {
        page.Size(PageSizes.A4.Landscape());
        page.Margin(24);
        page.DefaultTextStyle(t => t.FontFamily("Inter").FontSize(11).FontColor(Ink));
    }

    private static string Facts(int? servings, int? minutes, int? calories) => string.Join(" · ", new[]
    {
        servings switch { null => null, 1 => "1 Portion", { } several => $"{several} Portionen" },
        minutes is { } m ? $"{m} Min." : null,
        calories is { } c ? $"{c} kcal" : null,
    }.OfType<string>());

    private static string AmountOf(Amount? amount) =>
        amount is null ? "nach Geschmack" : AmountTexts.Of(new AmountDto(amount.Value, amount.Unit.Code));
}
