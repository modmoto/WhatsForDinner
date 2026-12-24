namespace WhatsForDinner.Domain.Households;

/// <summary>Owns all data of the people who cook together.</summary>
public sealed class Household
{
    private readonly List<string> _members;

    private Household(Guid id, IEnumerable<string> members, HouseholdSettings settings) =>
        (Id, _members, Settings) = (id, [.. members], settings);

    public Guid Id { get; }

    /// <summary>User ids of the identity provider (claim "sub").</summary>
    public IReadOnlyList<string> Members => _members;

    public HouseholdSettings Settings { get; private set; }

    public static Household Create(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return new Household(Guid.NewGuid(), [userId], HouseholdSettings.Default);
    }

    /// <summary>For the persistence adapter.</summary>
    public static Household Restore(Guid id, IEnumerable<string> members, HouseholdSettings settings) =>
        new(id, members, settings);

    public void Change(HouseholdSettings settings) => Settings = settings;
}
