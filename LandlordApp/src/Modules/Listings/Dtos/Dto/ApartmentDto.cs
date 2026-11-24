using Lander.src.Modules.Listings.Models;
namespace Lander.src.Modules.Listings.Dtos.Dto;
public class ApartmentDto
{
    public int ApartmentId { get; set; }
    public string Title { get; set; } = null!;
    public decimal Rent { get; set; }
    public decimal? Price { get; set; }
    public string Address { get; set; } = null!;
    public string City { get; set; } = null!;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? SizeSquareMeters { get; set; }
    public ApartmentType? ApartmentType { get; set; }
    public ListingType ListingType { get; set; }
    public bool? IsFurnished { get; set; }
    public bool IsImmediatelyAvailable { get; set; }
    public bool IsLookingForRoommate { get; set; }
    /// <summary>A tenant who lives there is looking for a roommate; the apartment itself is not for rent.</summary>
    public bool RoommateSoughtByTenant { get; set; }
    public bool IsFeatured { get; set; }
    public DateTime? FeaturedUntil { get; set; }
    public List<ApartmentImageDto>? ApartmentImages { get; set; }
    public decimal? AverageRating { get; set; }
    public int ReviewCount { get; set; }
}
public class GetApartmentDto
{
    public int ApartmentId { get; set; }
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public decimal Rent { get; set; }
    public decimal? Price { get; set; }
    public string Address { get; set; } = null!;
    public string City { get; set; } = null!;
    public string PostalCode { get; set; } = null!;
    public DateOnly AvailableFrom { get; set; }
    public DateOnly AvailableUntil { get; set; }
    public int NumberOfRooms { get; set; }
    public bool RentIncludeUtilities { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int? SizeSquareMeters { get; set; }
    public ApartmentType ApartmentType { get; set; }
    public ListingType ListingType { get; set; }
    public bool IsFurnished { get; set; }
    public bool HasBalcony { get; set; }
    public bool HasElevator { get; set; }
    public bool HasParking { get; set; }
    public bool HasInternet { get; set; }
    public bool HasAirCondition { get; set; }
    public bool IsPetFriendly { get; set; }
    public bool IsSmokingAllowed { get; set; }
    public decimal? DepositAmount { get; set; }
    public int? MinimumStayMonths { get; set; }
    public int? MaximumStayMonths { get; set; }
    public bool IsImmediatelyAvailable { get; set; }
    public bool IsLookingForRoommate { get; set; }
    /// <summary>Who to write to about the room: the landlord, or the tenant who is looking.</summary>
    public int? RoommateSoughtByUserId { get; set; }
    public string? RoommateSoughtByName { get; set; }
    /// <summary>True when a tenant who lives there is looking, not the landlord.</summary>
    public bool RoommateSoughtByTenant { get; set; }
    public DateTime? RoommateSoughtUntil { get; set; }
    /// <summary>False for a tenant's roommate post in a rented apartment whose listing is not published.</summary>
    public bool IsActive { get; set; }
    public string? ContactPhone { get; set; }
    public bool IsFeatured { get; set; }
    public DateTime? FeaturedUntil { get; set; }
    public int? LandlordId { get; set; }
    public string? LandlordName { get; set; }
    public string? LandlordEmail { get; set; }
    public decimal? AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public List<ApartmentImageDto>? ApartmentImages { get; set; }
}
