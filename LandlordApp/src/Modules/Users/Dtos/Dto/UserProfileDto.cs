namespace Lander.src.Modules.Users.Dtos.Dto;
public class UserProfileDto
{
    public int UserId { get; set; }
    public Guid UserGuid { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? PhoneNumber { get; set; }
    public string? ProfilePicture { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public bool IsActive { get; set; }
    public bool AnalyticsConsent { get; set; }
    public bool ChatHistoryConsent { get; set; }
    public bool ProfileVisibility { get; set; }
    public bool IsIncognito { get; set; }
    /// <summary>Chosen chat background; null = the default (own profile only).</summary>
    public string? ChatBackground { get; set; }
    public int TokenBalance { get; set; }
    public int? UserRoleId { get; set; }
    public string? RoleName { get; set; }
    public DateTime? CreatedDate { get; set; }
    
    // Premium features state
    public bool HasPersonalAnalytics { get; set; }
    public int ListingCredits { get; set; }
    public DateTime? BoostedUntil { get; set; }
    public DateTime? PriorityInboxUntil { get; set; }

    // Two-step sign-in (own profile only)
    public bool TwoFactorEnabled { get; set; }
    /// <summary>Some features of this account work only while two-step sign-in is on.</summary>
    public bool TwoFactorRequired { get; set; }

    // Rating information
    public decimal? AverageRating { get; set; }
    public int ReviewCount { get; set; }
}
