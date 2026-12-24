using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Application.Households;

/// <summary>Code: to be handed to the invited person, it is not stored.</summary>
public sealed record NewInvitation(string Code, DateTimeOffset ExpiresAt);

public sealed class InviteToHousehold(IHouseholdRepository households, GetHousehold get, IClock clock)
{
    public async Task<NewInvitation> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var household = await get.ExecuteAsync(householdId, ct);
        var (code, invitation) = household.Invite(clock.Now);
        await households.SaveAsync(household, ct);
        return new NewInvitation(code, invitation.ExpiresAt);
    }
}

/// <summary>Who joins leaves the old household; one without members is deleted.</summary>
public sealed class JoinHousehold(IHouseholdRepository households, IClock clock)
{
    public async Task ExecuteAsync(string userId, string? name, string code, CancellationToken ct = default)
    {
        var hash = Household.HashOf(code);
        var household = await households.FindByInvitationAsync(hash, ct)
                        ?? throw new DomainException(DomainError.InvitationInvalid);
        var old = await households.FindByMemberAsync(userId, ct);
        household.Join(code, new Member(userId, name), clock.Now);
        if (!await households.TryTakeInvitationAsync(household.Id, hash, ct))
            throw new DomainException(DomainError.InvitationInvalid);

        // first out of the old one: a user belongs to one household only
        if (old is not null)
        {
            old.Leave(userId);
            if (old.Members.Count == 0) await households.DeleteAsync(old.Id, ct);
            else await households.SaveAsync(old, ct);
        }

        await households.SaveAsync(household, ct);
    }
}

/// <summary>The removed person gets a new, empty household with the next request.</summary>
public sealed class RemoveMember(IHouseholdRepository households, GetHousehold get)
{
    public async Task<Household> ExecuteAsync(
        Guid householdId, string byUserId, string userId, CancellationToken ct = default)
    {
        var household = await get.ExecuteAsync(householdId, ct);
        household.Remove(userId, byUserId);
        await households.SaveAsync(household, ct);
        return household;
    }
}
