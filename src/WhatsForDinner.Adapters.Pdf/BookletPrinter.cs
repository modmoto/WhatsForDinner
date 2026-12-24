using System.Globalization;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Pdf;

/// <summary>A recipe on the plan of two weeks is printed once.</summary>
internal sealed class BookletPrinter : IBookletPrinter
{
    private const string Radish = "#c8184f";
    private const string Ink = "#231a29";
    private const string Muted = "#6b6272";
    private const string Line = "#e4e5df";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    static BookletPrinter() => Settings.License = LicenseType.Community;

    public byte[] Print(Booklet booklet)
    {
        // merging works on files only
        var folder = Directory.CreateTempSubdirectory("booklet");
        try
        {
            var parts = 0;
            string Save(byte[] pdf)
            {
                var path = Path.Combine(folder.FullName, $"{parts++}.pdf");
                File.WriteAllBytes(path, pdf);
                return path;
            }

            var cover = Save(Cover(booklet));
            var recipes = booklet.Weeks.SelectMany(w => w.Dishes).DistinctBy(d => d.RecipeId)
                .Select(d => Save(d.Card ?? Page(d))).ToList();
            if (recipes.Count == 0) return File.ReadAllBytes(cover);

            var merged = Path.Combine(folder.FullName, "booklet.pdf");
            recipes.Aggregate(DocumentOperation.LoadFile(cover), (pdf, part) => pdf.MergeFile(part)).Save(merged);
            return File.ReadAllBytes(merged);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static byte[] Cover(Booklet booklet) => Document.Create(document => document.Page(page =>
    {
        Style(page);
        page.Header().PaddingBottom(24).Column(header =>
        {
            header.Item().Text("Was gibt’s zu essen?").FontSize(36).Bold().FontColor(Radish);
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
                    .FontSize(15).Bold();
                if (week.Dishes.Count == 0) content.Item().Text("Keine Gerichte geplant.").FontColor(Muted);
                foreach (var dish in week.Dishes)
                    content.Item().ShowEntire().Row(row =>
                    {
                        row.Spacing(14);
                        var picture = row.ConstantItem(110).Height(74);
                        if (dish.Picture is not null) picture.Image(dish.Picture).FitArea();
                        row.RelativeItem().AlignMiddle().Column(text =>
                        {
                            text.Item().Text(dish.Name).FontSize(14).Bold();
                            if (dish.Headline is not null) text.Item().Text(dish.Headline).FontColor(Muted);
                            text.Item().Text(Facts(dish)).FontSize(9).FontColor(Muted);
                        });
                    });
            }
        });
    })).GeneratePdf();

    /// <summary>For a recipe without a card of its own, such as the household's.</summary>
    private static byte[] Page(BookletDish dish) => Document.Create(document => document.Page(page =>
    {
        Style(page);
        page.Content().Column(content =>
        {
            content.Spacing(10);
            content.Item().Text(dish.Name).FontSize(24).Bold().FontColor(Radish);
            if (dish.Headline is not null) content.Item().Text(dish.Headline).FontSize(13);
            content.Item().Text(Facts(dish)).FontColor(Muted);
            if (dish.Picture is not null) content.Item().MaxHeight(220).Image(dish.Picture).FitArea();
            if (dish.Ingredients.Count > 0) content.Item().PaddingTop(8).Text("Zutaten").FontSize(15).Bold();
            foreach (var ingredient in dish.Ingredients)
                content.Item().BorderBottom(1).BorderColor(Line).Row(row =>
                {
                    row.ConstantItem(100).Text(AmountOf(ingredient.Amount));
                    row.RelativeItem().Text(ingredient.Name);
                });
            if (dish.Steps.Count > 0) content.Item().PaddingTop(8).Text("Zubereitung").FontSize(15).Bold();
            for (var i = 0; i < dish.Steps.Count; i++)
            {
                var (number, step) = (i + 1, dish.Steps[i]);
                content.Item().Row(row =>
                {
                    row.ConstantItem(24).Text($"{number}.").Bold().FontColor(Radish);
                    row.RelativeItem().Text(step);
                });
            }
        });
    })).GeneratePdf();

    private static void Style(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(40);
        page.DefaultTextStyle(t => t.FontSize(11).FontColor(Ink));
    }

    private static string Facts(BookletDish dish) => string.Join(" · ", new[]
    {
        dish.Servings == 1 ? "1 Portion" : $"{dish.Servings} Portionen",
        dish.Minutes is { } minutes ? $"{minutes} Min." : null,
        dish.Calories is { } calories ? $"{calories} kcal" : null,
    }.OfType<string>());

    private static string AmountOf(Amount? amount) =>
        amount is null ? "nach Geschmack" : AmountTexts.Of(new AmountDto(amount.Value, amount.Unit.Code));
}
