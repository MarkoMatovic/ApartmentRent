using System.ComponentModel.DataAnnotations.Schema;
using Lander.src.Common;
using Lander.src.Modules.ApartmentApplications.Models;
using Lander.src.Modules.Communication.Models;
using Lander.src.Modules.Listings.Models;
using Lander.src.Modules.Reviews.Modules;
namespace Lander.src.Modules.Users.Domain.Aggregates.RolesAggregate
{
    public class User : IAggregateRoot
    {
        public int UserId { get; set; }
        public Guid UserGuid { get; set; }
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
        public bool IsActive { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string? PhoneNumber { get; set; }
        public string? ProfilePicture { get; set; }

        // Two-step sign-in (authenticator app); required for the admin powers of an Admin.
        public bool TwoFactorEnabled { get; set; }
        /// <summary>Base32 secret, encrypted with Data Protection. Set during setup, used once enabled.</summary>
        public string? TwoFactorSecret { get; set; }
        /// <summary>JSON list of hashes of the unused recovery codes.</summary>
        public string? TwoFactorRecoveryCodes { get; set; }
        /// <summary>Time step of the last accepted code: a code is never accepted twice.</summary>
        public long? TwoFactorLastStep { get; set; }

        // Privacy Settings
        public bool AnalyticsConsent { get; set; } = true;
        public bool ChatHistoryConsent { get; set; } = true;
        public bool ProfileVisibility { get; set; } = true;

        /// <summary>Chosen chat background (one of <see cref="Lander.Helpers.ChatBackgrounds.All"/>); null = the default.</summary>
        public string? ChatBackground { get; set; }

        // Premium Features
        public bool HasPersonalAnalytics { get; set; } = false;
        public bool HasLandlordAnalytics { get; set; } = false;
        public int TokenBalance { get; set; } = 3;
        public bool IsIncognito { get; set; } = false;
        /// <summary>Number of listing-publish credits remaining (each credit = 1 apartment creation).</summary>
        public int ListingCredits { get; set; } = 0;
        /// <summary>Until when the user's Priority Inbox feature is active (messages from verified users are flagged).</summary>
        public DateTime? PriorityInboxUntil { get; set; }
        /// <summary>Until when the user's analytics subscription is active. Null = not subscribed or subscription cancelled manually.</summary>
        public DateTime? AnalyticsUntil { get; set; }

        // Login lockout
        public int FailedLoginAttempts { get; set; } = 0;
        public DateTime? LockoutUntil { get; set; }

        // Email verification
        public string? EmailVerificationToken { get; set; }
        public DateTime? EmailVerificationTokenExpiry { get; set; }
        public DateTime? EmailVerifiedAt { get; set; }

        // Password reset
        public string? PasswordResetToken { get; set; }
        public DateTime? PasswordResetTokenExpiry { get; set; }

        public int? UserRoleId { get; set; }
        public Guid? CreatedByGuid { get; set; }
        public DateTime? CreatedDate { get; set; }
        public Guid? ModifiedByGuid { get; set; }
        public DateTime? ModifiedDate { get; set; }
        [NotMapped]
        public virtual ICollection<ApartmentApplication> ApartmentApplications { get; set; } = new List<ApartmentApplication>();
        [NotMapped]
        public virtual ICollection<Apartment> Apartments { get; set; } = new List<Apartment>();
        [NotMapped]
        public virtual ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
        [NotMapped]
        public virtual ICollection<Message> MessageReceivers { get; set; } = new List<Message>();
        [NotMapped]
        public virtual ICollection<Message> MessageSenders { get; set; } = new List<Message>();
        [NotMapped]
        public virtual ICollection<Review> ReviewLandlords { get; set; } = new List<Review>();
        [NotMapped]
        public virtual ICollection<Review> ReviewTenants { get; set; } = new List<Review>();
        [NotMapped]
        public virtual ICollection<SearchPreference> SearchPreferences { get; set; } = new List<SearchPreference>();
        public virtual Role? UserRole { get; set; }

        [System.ComponentModel.DataAnnotations.Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}
