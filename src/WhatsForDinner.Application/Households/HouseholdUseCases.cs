using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;

namespace WhatsForDinner.Application.Households;

/// <summary>The household of a signed-in user; the first sign-in creates it.</summary>
public sealed class EnterHousehold(IHouseholdRepository households)
{
    public async Task<Household> ExecuteAsync(string userId, string? name = null, CancellationToken ct = default)
    {
        if (await households.FindByMemberAsync(userId, ct) is { } existing)
        {
            if (existing.Rename(userId, name)) await households.SaveAsync(existing, ct);
            return existing;
        }

        var created = Household.Create(userId, name);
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
        int? proposalCount, IReadOnlyList<DishWish>? mix = null, CancellationToken ct = default)
    {
        var settings = new HouseholdSettings(dishesPerWeek, defaultServings, proposalCount, mix);
        var household = await get.ExecuteAsync(householdId, ct);
        household.Change(settings);
        await households.SaveAsync(household, ct);
        return household;
    }
}

/// <summary>Replaces the whole profile.</summary>
public sealed class ChangeDietProfile(
    IHouseholdRepository households, IIngredientRepository ingredients, GetHousehold get)
{
    public async Task<Household> ExecuteAsync(Guid householdId, DietProfile profile, CancellationToken ct = default)
    {
        var household = await get.ExecuteAsync(householdId, ct);
        var catalogue = await ingredients.LoadAsync(ct);
        // an ingredient that left the catalogue must not block every later change
        if (profile.NeverEat.Except(household.DietProfile.NeverEat).Any(id => catalogue.Find(id) is null))
            throw new DomainException(DomainError.IngredientUnknown);
        household.Change(profile);
        await households.SaveAsync(household, ct);
        return household;
    }
}
