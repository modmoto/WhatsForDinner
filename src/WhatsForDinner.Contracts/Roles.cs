namespace WhatsForDinner.Contracts;

/// <summary>
/// Roles the identity provider gives in the claim "role". One place for server (policies) and app (what to show).
/// </summary>
public static class Roles
{
    public const string Admin = "admin-whats-for-dinner";
    public const string Premium = "premium-whats-for-dinner";

    /// <summary>Who may use the app without limit: premium users and admins.</summary>
    public static bool MayUse(Func<string, bool> isInRole) => isInRole(Premium) || isInRole(Admin);
}
