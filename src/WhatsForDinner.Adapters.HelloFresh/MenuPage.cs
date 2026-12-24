using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.HelloFresh;

internal static class MenuPage
{
    public static IReadOnlyList<MenuDish> Parse(string html, string isoWeek)
    {
        var menu = PageData.Read<Menu>(html);
        if (menu.Courses is null) throw new InvalidDataException("The menu page has an unknown format.");
        if (menu.ActiveWeek != isoWeek) return [];

        return
        [
            .. menu.Courses
                .Select(c => c.Recipe)
                .OfType<Dish>()
                .Where(d => !string.IsNullOrWhiteSpace(d.Id) && Uri.TryCreate(d.WebsiteUrl, UriKind.Absolute, out _))
                .DistinctBy(d => d.Id)
                .Select(d => new MenuDish(d.Id!, d.Name?.Trim() ?? "", new Uri(d.WebsiteUrl!),
                    d.Tags?.Any(t => t.Type == "new") == true)),
        ];
    }

    private sealed record Menu(string? ActiveWeek, List<Course>? Courses);

    private sealed record Course(Dish? Recipe);

    private sealed record Dish(string? Id, string? Name, string? WebsiteUrl, List<Tag>? Tags);

    private sealed record Tag(string? Type);
}
