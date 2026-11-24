using Lander.src.Modules.ApartmentApplications.Models;
using Lander.src.Modules.Reviews.Modules;
using Lander.src.Modules.Users.Domain.Aggregates.RolesAggregate;
namespace Lander.src.Modules.Listings.Models;
public partial class Apartment
{
    public int ApartmentId { get; set; }
    public int? LandlordId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public decimal Rent { get; set; }
    public decimal? Price { get; set; }
    public string Address { get; set; } = null!;
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public DateOnly? AvailableFrom { get; set; }
    public DateOnly? AvailableUntil { get; set; }
    public int? NumberOfRooms { get; set; }
    public bool? RentIncludeUtilities { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? SizeSquareMeters { get; set; }
    public ApartmentType ApartmentType { get; set; } = ApartmentType.Studio;
    public ListingType ListingType { get; set; } = ListingType.Rent;
    // Features moved to top-level properties for LINQ translation
    
   
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool IsFurnished { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasBalcony { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasElevator { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasParking { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasInternet { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool HasAirCondition { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool IsPetFriendly { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool IsSmokingAllowed { get; set; } = false;
    
    // .NET 10 Feature: JSON Features column
    public string Features { get; set; } = "{}";
    
    public decimal? DepositAmount { get; set; }
    public int? MinimumStayMonths { get; set; }
    public int? MaximumStayMonths { get; set; }
    public bool IsImmediatelyAvailable { get; set; } = false;
    public bool IsLookingForRoommate { get; set; } = false;
    /// <summary>Who is looking for the roommate: the landlord, or a tenant who lives there. Messages go to them.</summary>
    public int? RoommateSoughtByUserId { get; set; }
    public string? ContactPhone { get; set; }
    public Guid? CreatedByGuid { get; set; }
    public DateTime? CreatedDate { get; set; }
    public Guid? ModifiedByGuid { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public virtual ICollection<ApartmentImage> ApartmentImages { get; set; } = new List<ApartmentImage>();
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public virtual ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public virtual User? Landlord { get; set; }
    /// <summary>The meaning of the listing's text for semantic search (float32 values), see ApartmentEmbeddingService.</summary>
    public byte[]? DescriptionVector { get; set; }
    /// <summary>Which model made <see cref="DescriptionVector"/>; another model's vectors are made again.</summary>
    public string? EmbeddingModel { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; }
    
    // Premium feature: Featured listing
    public bool IsFeatured { get; set; } = false;
    public DateTime? FeaturedUntil { get; set; }

    // Listing expiration
    /// <summary>UTC timestamp when this listing expires (IsActive → false). Set at creation, reset on renewal.</summary>
    public DateTime? ListingExpiresAt { get; set; }
    /// <summary>UTC timestamp when the expiry-reminder notification was last sent. Prevents duplicate alerts.</summary>
    public DateTime? ReminderSentAt { get; set; }

    [System.ComponentModel.DataAnnotations.Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
