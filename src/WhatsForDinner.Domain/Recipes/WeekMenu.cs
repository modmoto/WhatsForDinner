using System.Globalization;

namespace WhatsForDinner.Domain.Recipes;

public readonly record struct IsoWeek(int Year, int Week)
{
    private const string HouseholdZone = "Europe/Berlin";

    /// <summary>The week the household is in at that time.</summary>
    public static IsoWeek Of(DateTimeOffset time)
    {
        var local = LocalTime(time);
        return new(ISOWeek.GetYear(local), ISOWeek.GetWeekOfYear(local));
    }

    /// <summary>What the household's clock and calendar show.</summary>
    public static DateTime LocalTime(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, TimeZoneInfo.FindSystemTimeZoneById(HouseholdZone)).DateTime;

    public bool Exists => Year is >= 1 and <= 9998 && Week >= 1 && Week <= ISOWeek.GetWeeksInYear(Year);

    public IsoWeek Next() => Week < ISOWeek.GetWeeksInYear(Year) ? this with { Week = Week + 1 } : new(Year + 1, 1);

    /// <summary>Negative if the other week is later.</summary>
    public int WeeksSince(IsoWeek other) => (Monday.DayNumber - other.Monday.DayNumber) / 7;

    private DateOnly Monday => DateOnly.FromDateTime(ISOWeek.ToDateTime(Year, Week, DayOfWeek.Monday));

    public override string ToString() => $"{Year}-W{Week:00}";
}

/// <summary>
/// One dish of a menu. Id, name and page are the menu's; the recipe can be another version of the dish, and several
/// entries can lead to the same one. No recipe: not read yet.
/// </summary>
public sealed record MenuEntry(string DishId, string DishName, Uri Page, Guid? RecipeId, DateTimeOffset? FetchedAt)
{
    /// <summary>The source calls the dish new.</summary>
    public bool IsNew { get; init; }
}

public sealed record WeekMenu(IsoWeek Week, IReadOnlyList<MenuEntry> Entries);
