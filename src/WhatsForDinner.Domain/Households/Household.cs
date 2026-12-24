using System.Security.Cryptography;
using System.Text;
using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Households;

/// <summary>A person of a household. UserId: of the identity provider (claim "sub"). Name null: not known.</summary>
public sealed record Member(string UserId, string? Name);

/// <summary>An open invitation; only the hash of its code is kept.</summary>
public sealed record Invitation(string CodeHash, DateTimeOffset ExpiresAt);

/// <summary>Owns all data of the people who cook together.</summary>
public sealed class Household
{
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);
    private const int MaxOpenInvitations = 10;

    private readonly List<Member> _members;
    private readonly List<Invitation> _invitations;
    private readonly HashSet<string> _unwantedBasics;

    private Household(Guid id, IEnumerable<Member> members, HouseholdSettings settings, DietProfile dietProfile,
        IEnumerable<Invitation> invitations, IEnumerable<string> unwantedBasics) =>
        (Id, _members, Settings, DietProfile, _invitations, _unwantedBasics) =
        (id, [.. members], settings, dietProfile, [.. invitations], [.. unwantedBasics]);

    public Guid Id { get; }

    public IReadOnlyList<Member> Members => _members;

    public IReadOnlyList<Invitation> Invitations => _invitations;

    public HouseholdSettings Settings { get; private set; }

    public DietProfile DietProfile { get; private set; }

    public static Household Create(string userId, string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return new Household(Guid.NewGuid(), [new Member(userId, name)], HouseholdSettings.Default, DietProfile.Empty, [], []);
    }

    /// <summary>For the persistence adapter.</summary>
    public static Household Restore(Guid id, IEnumerable<Member> members, HouseholdSettings settings,
        DietProfile dietProfile, IEnumerable<Invitation>? invitations = null,
        IEnumerable<string>? unwantedBasics = null) =>
        new(id, members, settings, dietProfile, invitations ?? [], unwantedBasics ?? []);

    public void Change(HouseholdSettings settings) => Settings = settings;

    public void Change(DietProfile dietProfile) => DietProfile = dietProfile;

    /// <summary>Ids of the basic ingredients the household does not want to keep at home.</summary>
    public IReadOnlySet<string> UnwantedBasics => _unwantedBasics;

    public void KeepBasic(string ingredientId, bool isWanted)
    {
        if (isWanted) _unwantedBasics.Remove(ingredientId);
        else _unwantedBasics.Add(ingredientId);
    }

    public bool IsMember(string userId) => _members.Exists(m => m.UserId == userId);

    /// <summary>A name not given keeps the known one. False: nothing changed.</summary>
    public bool Rename(string userId, string? name)
    {
        var index = _members.FindIndex(m => m.UserId == userId);
        if (index < 0 || string.IsNullOrWhiteSpace(name) || _members[index].Name == name) return false;
        _members[index] = _members[index] with { Name = name };
        return true;
    }

    /// <summary>The code of a new invitation; it is valid once and cannot be read again later.</summary>
    public (string Code, Invitation Invitation) Invite(DateTimeOffset now)
    {
        var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var invitation = new Invitation(HashOf(code), now + InvitationLifetime);
        _invitations.RemoveAll(i => i.ExpiresAt <= now);
        if (_invitations.Count >= MaxOpenInvitations) _invitations.RemoveAt(0);
        _invitations.Add(invitation);
        return (code, invitation);
    }

    public static string HashOf(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    /// <summary>Uses the invitation up.</summary>
    public void Join(string code, Member member, DateTimeOffset now)
    {
        var hash = HashOf(code);
        var invitation = _invitations.Find(i => i.CodeHash == hash && i.ExpiresAt > now)
                         ?? throw new DomainException(DomainError.InvitationInvalid);
        if (IsMember(member.UserId)) throw new DomainException(DomainError.AlreadyMember);
        _invitations.Remove(invitation);
        _members.Add(member);
    }

    /// <summary>A member removes another one.</summary>
    public void Remove(string userId, string byUserId)
    {
        if (userId == byUserId) throw new DomainException(DomainError.CannotRemoveYourself);
        if (!IsMember(userId)) throw new DomainException(DomainError.MemberUnknown);
        Leave(userId);
    }

    /// <summary>For who joins another household.</summary>
    public void Leave(string userId) => _members.RemoveAll(m => m.UserId == userId);
}
