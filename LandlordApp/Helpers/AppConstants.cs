namespace Lander.Helpers;

/// <summary>Role name constants — use instead of inline string literals.</summary>
public static class RoleConstants
{
    public const string Guest            = "Guest";
    public const string Tenant           = "Tenant";
    public const string Landlord         = "Landlord";
    public const string TenantLandlord   = "TenantLandlord";
    public const string PremiumTenant    = "Premium Tenant";
    public const string PremiumLandlord  = "Premium Landlord";
    public const string Admin            = "Admin";
}

/// <summary>Subscription plan ID constants — must match Payments:Plans config keys.</summary>
public static class PlanConstants
{
    public const string PersonalAnalytics  = "personal_analytics";
    public const string LandlordAnalytics  = "landlord_analytics";
}

/// <summary>
/// The chat backgrounds a user can choose (drawn by the browser; the server only remembers the choice).
/// Kept in step with front-land/src/components/Chat/chatBackgrounds.ts.
/// </summary>
public static class ChatBackgrounds
{
    public static readonly IReadOnlyList<string> All = ["sky", "mint", "sand", "lavender", "dots", "homes"];

    public static bool IsKnown(string? id) => id is not null && All.Contains(id);
}

/// <summary>JWT claim name constants.</summary>
public static class ClaimConstants
{
    public const string UserId                 = "userId";
    public const string IsActive               = "isActive";
    public const string HasPersonalAnalytics   = "hasPersonalAnalytics";
    public const string HasLandlordAnalytics   = "hasLandlordAnalytics";
    public const string TokenBalance           = "tokenBalance";
    public const string IsIncognito            = "isIncognito";
    public const string UserRoleId             = "userRoleId";
    public const string PhoneNumber            = "phone_number";
    public const string Permission             = "permission";
}
