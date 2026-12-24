using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Households;

/// <summary>The household of a signed-in user; the first sign-in creates it.</summary>
public sealed class EnterHousehold(IHouseholdRepository households)
{
    public async Task<Household> ExecuteAsync(string userId, CancellationToken ct = default)
    {
        if (await households.FindByMemberAsync(userId, ct) is { } existing) return existing;
        var created = Household.Create(userId);
        if (await households.TryAddAsync(created, ct)) return created;
        // a parallel request of the same user was faster
        return await households.FindByMemberAsync(userId, ct)
               ?? throw new InvalidOperationException("The household could not be created.");
    }
}

public sealed class GetHousehold(IHouseholdRepository households)
{
    public async Task<Household> ExecuteAsync(Guid householdId, CancellationToken ct = default) =>
        await households.FindAsync(householdId, ct)
        ?? throw new InvalidOperationException("The household does not exist.");
}

public sealed class ChangeHouseholdSettings(IHouseholdRepository households, GetHousehold get)
{
    public async Task<Household> ExecuteAsync(Guid householdId, int dishesPerWeek, int defaultServings,
        int? proposalCount, CancellationToken ct = default)
    {
        var settings = new HouseholdSettings(dishesPerWeek, defaultServings, proposalCount);
        var household = await get.ExecuteAsync(householdId, ct);
        household.Change(settings);
        await households.SaveAsync(household, ct);
        return household;
    }
}
