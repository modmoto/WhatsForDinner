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

    /// <summary>Apart from the ids, which have a unique index.</summary>
    public List<MemberNameDoc> Names { get; set; } = [];

    public List<InvitationDoc> Invitations { get; set; } = [];
    public int DishesPerWeek { get; set; }
    public int DefaultServings { get; set; }
    public int? ProposalCount { get; set; }
    public List<DishWish> Mix { get; set; } = [];

    /// <summary>Null: never set.</summary>
    public DietProfileDoc? DietProfile { get; set; }

    public List<string> UnwantedBasics { get; set; } = [];

    public List<string> ExtraBasics { get; set; } = [];

    public List<MergeDoc> Merges { get; set; } = [];
}

internal sealed class MergeDoc
{
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
}

internal sealed class MemberNameDoc
{
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
}

internal sealed class InvitationDoc
{
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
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

    public async Task<Household?> FindByInvitationAsync(string codeHash, CancellationToken ct = default) =>
        ToDomain(await context.Households.Find(d => d.Invitations.Any(i => i.CodeHash == codeHash))
            .FirstOrDefaultAsync(ct));

    public async Task<bool> TryTakeInvitationAsync(Guid householdId, string codeHash, CancellationToken ct = default)
    {
        var result = await context.Households.UpdateOneAsync(d => d.Id == householdId,
            Builders<HouseholdDoc>.Update.PullFilter(d => d.Invitations, i => i.CodeHash == codeHash),
            cancellationToken: ct);
        return result.ModifiedCount > 0;
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        context.Households.DeleteOneAsync(d => d.Id == id, ct);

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
        Members = [.. household.Members.Select(x => x.UserId)],
        Names =
        [
            .. household.Members.Where(x => x.Name is not null)
                .Select(x => new MemberNameDoc { UserId = x.UserId, Name = x.Name! }),
        ],
        Invitations =
        [
            .. household.Invitations.Select(x => new InvitationDoc
                { CodeHash = x.CodeHash, ExpiresAt = x.ExpiresAt.UtcDateTime }),
        ],
        DishesPerWeek = household.Settings.DishesPerWeek,
        DefaultServings = household.Settings.DefaultServings,
        ProposalCount = household.Settings.ProposalCount,
        Mix = [.. household.Settings.Mix],
        UnwantedBasics = [.. household.UnwantedBasics.Order()],
        ExtraBasics = [.. household.ExtraBasics.Order()],
        Merges = [.. household.Merges.Select(x => new MergeDoc { Source = x.Key, Target = x.Value })],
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
        : Household.Restore(d.Id,
            d.Members.Select(id => new Member(id, d.Names.Find(n => n.UserId == id)?.Name)),
            new(d.DishesPerWeek, d.DefaultServings, d.ProposalCount, DishWishes.Known(d.Mix)),
            d.DietProfile is { } p ? new(p.Diet, p.Allergies, p.AvoidTraces, p.NeverEat) : DietProfile.Empty,
            d.Invitations.Select(i => new Invitation(i.CodeHash, new DateTimeOffset(i.ExpiresAt, TimeSpan.Zero))),
            d.UnwantedBasics,
            d.Merges.ToDictionary(x => x.Source, x => x.Target),
            d.ExtraBasics);
}
