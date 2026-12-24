using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class HouseholdDoc
{
    public Guid Id { get; set; }
    public List<string> Members { get; set; } = [];
    public int DishesPerWeek { get; set; }
    public int DefaultServings { get; set; }
    public int? ProposalCount { get; set; }
}

internal sealed class HouseholdRepository(MongoContext context) : IHouseholdRepository
{
    public async Task<Household?> FindByMemberAsync(string userId, CancellationToken ct = default) =>
        ToDomain(await context.Households.Find(d => d.Members.Contains(userId)).FirstOrDefaultAsync(ct));

    public async Task<Household?> FindAsync(Guid id, CancellationToken ct = default) =>
        ToDomain(await context.Households.Find(d => d.Id == id).FirstOrDefaultAsync(ct));

    public async Task<bool> TryAddAsync(Household household, CancellationToken ct = default)
    {
        try
        {
            await context.Households.InsertOneAsync(ToDoc(household), cancellationToken: ct);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public Task SaveAsync(Household household, CancellationToken ct = default) =>
        context.Households.ReplaceOneAsync(d => d.Id == household.Id, ToDoc(household), cancellationToken: ct);

    private static HouseholdDoc ToDoc(Household household) => new()
    {
        Id = household.Id,
        Members = [.. household.Members],
        DishesPerWeek = household.Settings.DishesPerWeek,
        DefaultServings = household.Settings.DefaultServings,
        ProposalCount = household.Settings.ProposalCount,
    };

    private static Household? ToDomain(HouseholdDoc? d) => d is null
        ? null
        : Household.Restore(d.Id, d.Members, new(d.DishesPerWeek, d.DefaultServings, d.ProposalCount));
}
