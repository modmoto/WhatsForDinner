using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class HouseholdDoc
{
    public Guid Id { get; set; }
    public List<string> Members { get; set; } = [];
    public int DishesPerWeek { get; set; }
    public int DefaultServings { get; set; }
    public int? ProposalCount { get; set; }
    public List<DishWish> Mix { get; set; } = [];

    /// <summary>Null: never set.</summary>
    public DietProfileDoc? DietProfile { get; set; }
}

internal sealed class DietProfileDoc
{
    public Diet? Diet { get; set; }
    public List<Allergen> Allergies { get; set; } = [];
    public bool AvoidTraces { get; set; }
    public List<string> NeverEat { get; set; } = [];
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
        Mix = [.. household.Settings.Mix],
        DietProfile = new DietProfileDoc
        {
            Diet = household.DietProfile.Diet,
            Allergies = [.. household.DietProfile.Allergies.Order()],
            AvoidTraces = household.DietProfile.AvoidTraces,
            NeverEat = [.. household.DietProfile.NeverEat.Order()],
        },
    };

    private static Household? ToDomain(HouseholdDoc? d) => d is null
        ? null
        : Household.Restore(d.Id, d.Members, new(d.DishesPerWeek, d.DefaultServings, d.ProposalCount, d.Mix),
            d.DietProfile is { } p ? new(p.Diet, p.Allergies, p.AvoidTraces, p.NeverEat) : DietProfile.Empty);
}
