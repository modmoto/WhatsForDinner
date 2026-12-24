using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class WeekMenuDoc
{
    /// <summary>The ISO week, such as "2027-W02".</summary>
    public string Id { get; set; } = "";

    public int Year { get; set; }
    public int Week { get; set; }
    public List<MenuEntryDoc> Entries { get; set; } = [];
}

internal sealed class MenuEntryDoc
{
    public string DishId { get; set; } = "";
    public string DishName { get; set; } = "";
    public string Page { get; set; } = "";
    public Guid? RecipeId { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }
    public bool IsNew { get; set; }
}

internal sealed class WeekMenuRepository(MongoContext context) : IWeekMenuRepository
{
    public async Task<IReadOnlyList<WeekMenu>> AllAsync(CancellationToken ct = default)
    {
        var docs = await context.WeekMenus.Find(_ => true).ToListAsync(ct);
        return [.. docs.Select(ToDomain)];
    }

    public async Task<WeekMenu?> FindAsync(IsoWeek week, CancellationToken ct = default)
    {
        var id = week.ToString();
        var doc = await context.WeekMenus.Find(d => d.Id == id).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    private static WeekMenu ToDomain(WeekMenuDoc d) => new(
        new IsoWeek(d.Year, d.Week),
        [
            .. d.Entries.Select(e =>
                new MenuEntry(e.DishId, e.DishName, new Uri(e.Page), e.RecipeId, e.FetchedAt) { IsNew = e.IsNew }),
        ]);

    public Task SaveAsync(WeekMenu menu, CancellationToken ct = default)
    {
        var doc = new WeekMenuDoc
        {
            Id = menu.Week.ToString(),
            Year = menu.Week.Year,
            Week = menu.Week.Week,
            Entries =
            [
                .. menu.Entries.Select(e => new MenuEntryDoc
                {
                    DishId = e.DishId,
                    DishName = e.DishName,
                    Page = e.Page.AbsoluteUri,
                    RecipeId = e.RecipeId,
                    FetchedAt = e.FetchedAt,
                    IsNew = e.IsNew,
                }),
            ],
        };
        return context.WeekMenus.ReplaceOneAsync(d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }
}
