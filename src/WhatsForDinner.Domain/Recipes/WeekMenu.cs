using System.Globalization;

namespace WhatsForDinner.Domain.Recipes;

public readonly record struct IsoWeek(int Year, int Week)
{
    public static IsoWeek Of(DateTimeOffset time) =>
        new(ISOWeek.GetYear(time.UtcDateTime), ISOWeek.GetWeekOfYear(time.UtcDateTime));

    public IsoWeek Next() => Week < ISOWeek.GetWeeksInYear(Year) ? this with { Week = Week + 1 } : new(Year + 1, 1);

    public override string ToString() => $"{Year}-W{Week:00}";
}

/// <summary>
/// One dish of a menu. Id, name and page are the menu's; the recipe can be another version of the dish, and several
/// entries can lead to the same one. No recipe: not read yet.
/// </summary>
public sealed record MenuEntry(string DishId, string DishName, Uri Page, Guid? RecipeId, DateTimeOffset? FetchedAt);

public sealed record WeekMenu(IsoWeek Week, IReadOnlyList<MenuEntry> Entries);
