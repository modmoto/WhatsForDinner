namespace WhatsForDinner.Domain.Households;

/// <summary>Owns all data of the people who cook together.</summary>
public sealed class Household
{
    private readonly List<string> _members;

    private Household(Guid id, IEnumerable<string> members, HouseholdSettings settings, DietProfile dietProfile) =>
        (Id, _members, Settings, DietProfile) = (id, [.. members], settings, dietProfile);

    public Guid Id { get; }

    /// <summary>User ids of the identity provider (claim "sub").</summary>
    public IReadOnlyList<string> Members => _members;

    public HouseholdSettings Settings { get; private set; }

    public DietProfile DietProfile { get; private set; }

    public static Household Create(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return new Household(Guid.NewGuid(), [userId], HouseholdSettings.Default, DietProfile.Empty);
    }

    /// <summary>For the persistence adapter.</summary>
    public static Household Restore(Guid id, IEnumerable<string> members, HouseholdSettings settings,
        DietProfile dietProfile) => new(id, members, settings, dietProfile);

    public void Change(HouseholdSettings settings) => Settings = settings;

    public void Change(DietProfile dietProfile) => DietProfile = dietProfile;
}
