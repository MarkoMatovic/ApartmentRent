using System.Security.Claims;
using Lander.Helpers;
using Lander.src.Common;
using Lander.src.Common.Exceptions;
using Lander.src.Infrastructure.Authorization;
using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Listings.Dtos.Dto;
using Lander.src.Modules.Listings.Dtos.InputDto;
using Lander.src.Modules.Listings.Helpers;
using Lander.src.Modules.Listings.Models;
using Lander.src.Modules.Listings.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Listings.Implementation;

public partial class ApartmentService
{
    public async Task<bool> ActivateApartmentAsync(int apartmentId)
    {
        var currentUserGuid = _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub")
            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var apartment = await _context.Apartments
            .FirstOrDefaultAsync(a => a.ApartmentId == apartmentId);
        if (apartment == null) return false;

        await RequireOwnerAsync(apartment);

        apartment.IsDeleted = false;
        apartment.IsActive = true;
        apartment.ModifiedByGuid = Guid.TryParse(currentUserGuid, out Guid parsedGuidMod) ? parsedGuidMod : null;
        apartment.ModifiedDate = _timeProvider.GetUtcNow().UtcDateTime;
        await _context.RunInTransactionAsync(async () =>
        {
            await _context.SaveEntitiesAsync();
                    });
        await InvalidateApartmentCachesAsync();
        return true;
    }

    public async Task<ApartmentDto> CreateApartmentAsync(ApartmentInputDto apartmentInputDto)
    {
        var currentUserGuid = _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub")
            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? callerGuid = Guid.TryParse(currentUserGuid, out var parsedGuid) ? parsedGuid : null;
        int? landlordId = null;
        if (callerGuid.HasValue)
        {
            landlordId = await _userLookup.GetUserIdByGuidAsync(parsedGuid);
            if (landlordId.HasValue)
            {
                await _roleUpgradeService.AutoUpgradeOnFirstListingAsync(landlordId.Value);

                // Listing credits: Landlord/Premium roles publish freely.
                // Tenant/Guest roles consume one credit per listing (purchased via /pricing → Oglas tab).
                var (roleName, credits) = await _userLookup.GetUserListingContextAsync(landlordId.Value);
                var isLandlordRole = roleName is
                    RoleConstants.Landlord or RoleConstants.TenantLandlord or
                    RoleConstants.PremiumLandlord or RoleConstants.PremiumTenant;

                if (!isLandlordRole)
                {
                    var deducted = await _userLookup.TryDeductListingCreditAsync(landlordId.Value);
                    if (!deducted)
                        // Log a warning but allow creation — enforcement can be tightened
                        // once all existing free listings have been grandfathered.
                        _logger.LogWarning(
                            "User {UserId} (role={Role}) created a listing with 0 credits. " +
                            "Consider enforcing credit gate once billing is live.",
                            landlordId.Value, roleName ?? "unknown");
                }
            }
        }
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var apartment = new Apartment
        {
            LandlordId = landlordId,
            Title = HtmlSanitizationHelper.SanitizePlainText(apartmentInputDto.Title)!,
            Description = HtmlSanitizationHelper.SanitizeRichText(apartmentInputDto.Description),
            Rent = apartmentInputDto.Rent,
            Price = apartmentInputDto.Price,
            Address = apartmentInputDto.Address,
            City = apartmentInputDto.City,
            PostalCode = apartmentInputDto.PostalCode,
            AvailableFrom = apartmentInputDto.AvailableFrom,
            AvailableUntil = apartmentInputDto.AvailableUntil,
            NumberOfRooms = apartmentInputDto.NumberOfRooms,
            RentIncludeUtilities = apartmentInputDto.RentIncludeUtilities ?? false,
            Latitude = apartmentInputDto.Latitude,
            Longitude = apartmentInputDto.Longitude,
            SizeSquareMeters = apartmentInputDto.SizeSquareMeters,
            ApartmentType = apartmentInputDto.ApartmentType ?? ApartmentType.Studio,
            ListingType = apartmentInputDto.ListingType ?? ListingType.Rent,
            IsFurnished = apartmentInputDto.IsFurnished ?? false,
            HasBalcony = apartmentInputDto.HasBalcony ?? false,
            HasElevator = apartmentInputDto.HasElevator ?? false,
            HasParking = apartmentInputDto.HasParking ?? false,
            HasInternet = apartmentInputDto.HasInternet ?? false,
            HasAirCondition = apartmentInputDto.HasAirCondition ?? false,
            IsPetFriendly = apartmentInputDto.IsPetFriendly ?? false,
            IsSmokingAllowed = apartmentInputDto.IsSmokingAllowed ?? false,
            DepositAmount = apartmentInputDto.DepositAmount,
            MinimumStayMonths = apartmentInputDto.MinimumStayMonths,
            MaximumStayMonths = apartmentInputDto.MaximumStayMonths,
            IsImmediatelyAvailable = apartmentInputDto.IsImmediatelyAvailable ?? false,
            IsLookingForRoommate = apartmentInputDto.IsLookingForRoommate ?? false,
            // The landlord put the notice up: messages about it go to them. It comes down with the listing.
            RoommateSoughtByUserId = apartmentInputDto.IsLookingForRoommate == true ? landlordId : null,
            ContactPhone = apartmentInputDto.ContactPhone,
            IsActive = true,
            CreatedByGuid = callerGuid,
            CreatedDate = now,
            ModifiedByGuid = callerGuid,
            ModifiedDate = now,
            ListingExpiresAt = now.AddDays(_configuration.GetValue<int>("Listings:ExpirationDays", 30))
        };
        // Serijalizacija features u JSON kolonu (NotMapped properties se ne čuvaju direktno)
        apartment.Features = ApartmentFeaturesHelper.Serialize(
            apartment.IsFurnished, apartment.HasBalcony, apartment.HasElevator,
            apartment.HasParking, apartment.HasInternet, apartment.HasAirCondition,
            apartment.IsPetFriendly, apartment.IsSmokingAllowed);
        // The form does not collect coordinates: derive them from the street address so the map shows.
        if (!apartment.Latitude.HasValue || !apartment.Longitude.HasValue)
            await ApplyGeocodingAsync(apartment);
        await _context.RunInTransactionAsync(async () =>
        {
            _context.Apartments.Add(apartment);
            await _context.SaveEntitiesAsync(); // Save apartment first to get ApartmentId
            if (apartmentInputDto.ImageUrls != null && apartmentInputDto.ImageUrls.Any())
            {
                var apartmentImages = apartmentInputDto.ImageUrls
                    .Select(ToImageStorageKey)
                    .Where(key => key is not null)
                    .Select((key, index) => new ApartmentImage
                    {
                        ApartmentId = apartment.ApartmentId,
                        BlobPath = key,
                        ThumbnailPath = ImageThumbnailFactory.DeriveThumbnailKey(key!),
                        DisplayOrder = index,
                        IsPrimary = index == 0,
                        IsDeleted = false,
                        CreatedByGuid = callerGuid,
                        CreatedDate = now,
                        ModifiedByGuid = callerGuid,
                        ModifiedDate = now
                    }).ToList();
                _context.ApartmentImages.AddRange(apartmentImages);
                await _context.SaveEntitiesAsync(); // Save images
            }
                    });
        await InvalidateApartmentCachesAsync();
        _auditLog.Log("CreateApartment", "Apartment", apartment.ApartmentId, currentUserGuid);
        var createdId = apartment.ApartmentId;
        _scheduler.Enqueue<Lander.src.Modules.Listings.Services.ApartmentEmbeddingService>(s => s.EmbedAsync(createdId));

        if (apartment.IsActive)
        {
            await _notificationService.NotifyNewListingAsync(apartment.Title, apartment.City ?? string.Empty);

            // Alert users whose saved searches match this new listing, in the background: it is one
            // notification and one update per matching search, which must not hold up the landlord.
            var alert = BuildAlertContext(apartment);
            _scheduler.Enqueue<IApartmentNotificationService>(s => s.NotifyNewListingMatchesAsync(alert));
        }

        return new ApartmentDto
        {
            ApartmentId = apartment.ApartmentId,
            Title = apartment.Title,
            Rent = apartment.Rent,
            Price = apartment.Price,
            Address = apartment.Address,
            City = apartment.City ?? string.Empty,
            Latitude = apartment.Latitude,
            Longitude = apartment.Longitude,
            SizeSquareMeters = apartment.SizeSquareMeters,
            ApartmentType = apartment.ApartmentType,
            ListingType = apartment.ListingType,
            IsFurnished = apartment.IsFurnished,
            IsImmediatelyAvailable = apartment.IsImmediatelyAvailable
        };
    }

    public async Task<bool> DeleteApartmentAsync(int apartmentId)
    {
        var currentUserGuid = _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub")
            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        // IgnoreQueryFilters: the global filter requires IsActive=true, but we must be
        // able to soft-delete a listing that was already deactivated.
        // The manual !a.IsDeleted guard prevents double-deleting an already deleted record.
        var apartment = await _context.Apartments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.ApartmentId == apartmentId && !a.IsDeleted);
        if (apartment == null) return false;

        await RequireOwnerAsync(apartment);

        // Notify saved search users BEFORE deactivating
        await _notificationService.NotifyListingRemovedAsync(apartmentId, apartment.Title);

        apartment.IsDeleted = true;
        apartment.IsActive = false;
        apartment.ModifiedByGuid = Guid.TryParse(currentUserGuid, out Guid tempGuid) ? tempGuid : null;
        apartment.ModifiedDate = _timeProvider.GetUtcNow().UtcDateTime;
        await _context.RunInTransactionAsync(async () =>
        {
            await _context.SaveEntitiesAsync();
                    });
        await InvalidateApartmentCachesAsync();
        _auditLog.Log("DeleteApartment", "Apartment", apartmentId, currentUserGuid);
        return true;
    }

    public async Task DeleteApartmentsByLandlordIdAsync(int landlordId)
    {
        // IgnoreQueryFilters: must soft-delete inactive listings too (IsActive=false
        // would otherwise be hidden by the global query filter).
        var apartments = await _context.Apartments
            .IgnoreQueryFilters()
            .Where(a => a.LandlordId == landlordId && !a.IsDeleted)
            .ToListAsync();

        if (!apartments.Any()) return;

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var apartment in apartments)
        {
            apartment.IsDeleted = true;
            apartment.IsActive = false;
            apartment.ModifiedDate = now;
        }

        await _context.RunInTransactionAsync(async () =>
        {
            await _context.SaveEntitiesAsync();
                    });
    }

    public async Task<ApartmentDto> UpdateApartmentAsync(int apartmentId, ApartmentUpdateInputDto updateDto)
    {
        var currentUserGuid = _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub")
            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? callerGuid = Guid.TryParse(currentUserGuid, out var cg) ? cg : null;
        // IgnoreQueryFilters: allow editing a deactivated (IsActive=false) listing.
        var apartment = await _context.Apartments
            .IgnoreQueryFilters()
            .Include(a => a.ApartmentImages)
            .FirstOrDefaultAsync(a => a.ApartmentId == apartmentId && !a.IsDeleted);
        if (apartment == null)
            throw new NotFoundException("Apartment not found or has been deleted");

        await RequireOwnerAsync(apartment);
        var textBefore = Lander.src.Modules.Listings.Services.ApartmentEmbeddingService.TextOf(apartment);

        // Restore NotMapped feature properties from the JSON column before applying partial updates.
        // Without this, any feature not present in updateDto would be silently reset to false.
        var existingFeatures = ApartmentFeaturesHelper.Deserialize(apartment.Features);
        apartment.IsFurnished       = existingFeatures.IsFurnished;
        apartment.HasBalcony        = existingFeatures.HasBalcony;
        apartment.HasElevator       = existingFeatures.HasElevator;
        apartment.HasParking        = existingFeatures.HasParking;
        apartment.HasInternet       = existingFeatures.HasInternet;
        apartment.HasAirCondition   = existingFeatures.HasAirCondition;
        apartment.IsPetFriendly     = existingFeatures.IsPetFriendly;
        apartment.IsSmokingAllowed  = existingFeatures.IsSmokingAllowed;

        // Capture old rent BEFORE applying the update — needed for price-drop detection.
        var oldRent = apartment.Rent;
        var oldAddress = apartment.Address;
        var oldCity = apartment.City;
        var oldPostalCode = apartment.PostalCode;
        var oldLatitude = apartment.Latitude;
        var oldLongitude = apartment.Longitude;

        if (updateDto.Title != null) apartment.Title = HtmlSanitizationHelper.SanitizePlainText(updateDto.Title)!;
        if (updateDto.Description != null) apartment.Description = HtmlSanitizationHelper.SanitizeRichText(updateDto.Description);
        if (updateDto.Rent.HasValue) apartment.Rent = updateDto.Rent.Value;
        if (updateDto.Price.HasValue) apartment.Price = updateDto.Price.Value;
        if (updateDto.Address != null) apartment.Address = updateDto.Address;
        if (updateDto.City != null) apartment.City = updateDto.City;
        if (updateDto.PostalCode != null) apartment.PostalCode = updateDto.PostalCode;
        if (updateDto.AvailableFrom.HasValue) apartment.AvailableFrom = updateDto.AvailableFrom.Value;
        if (updateDto.AvailableUntil.HasValue) apartment.AvailableUntil = updateDto.AvailableUntil.Value;
        if (updateDto.NumberOfRooms.HasValue) apartment.NumberOfRooms = updateDto.NumberOfRooms.Value;
        if (updateDto.RentIncludeUtilities.HasValue) apartment.RentIncludeUtilities = updateDto.RentIncludeUtilities.Value;
        if (updateDto.Latitude.HasValue) apartment.Latitude = updateDto.Latitude.Value;
        if (updateDto.Longitude.HasValue) apartment.Longitude = updateDto.Longitude.Value;

        // Keep the map pin in step with the address. A caller that sends *different* coordinates wins;
        // otherwise re-geocode when the address changed or the listing never had a pin.
        var addressChanged = apartment.Address != oldAddress || apartment.City != oldCity ||
                             apartment.PostalCode != oldPostalCode;
        var coordinatesChanged = apartment.Latitude != oldLatitude || apartment.Longitude != oldLongitude;
        if (!coordinatesChanged &&
            (addressChanged || !apartment.Latitude.HasValue || !apartment.Longitude.HasValue))
        {
            var located = await ApplyGeocodingAsync(apartment);
            // A pin that belongs to the old address is worse than no pin.
            if (!located && addressChanged)
            {
                apartment.Latitude = null;
                apartment.Longitude = null;
            }
        }
        if (updateDto.SizeSquareMeters.HasValue) apartment.SizeSquareMeters = updateDto.SizeSquareMeters.Value;
        if (updateDto.ApartmentType.HasValue) apartment.ApartmentType = updateDto.ApartmentType.Value;
        if (updateDto.ListingType.HasValue) apartment.ListingType = updateDto.ListingType.Value;
        if (updateDto.IsFurnished.HasValue) apartment.IsFurnished = updateDto.IsFurnished.Value;
        if (updateDto.HasBalcony.HasValue) apartment.HasBalcony = updateDto.HasBalcony.Value;
        if (updateDto.HasElevator.HasValue) apartment.HasElevator = updateDto.HasElevator.Value;
        if (updateDto.HasParking.HasValue) apartment.HasParking = updateDto.HasParking.Value;
        if (updateDto.HasInternet.HasValue) apartment.HasInternet = updateDto.HasInternet.Value;
        if (updateDto.HasAirCondition.HasValue) apartment.HasAirCondition = updateDto.HasAirCondition.Value;
        if (updateDto.IsPetFriendly.HasValue) apartment.IsPetFriendly = updateDto.IsPetFriendly.Value;
        if (updateDto.IsSmokingAllowed.HasValue) apartment.IsSmokingAllowed = updateDto.IsSmokingAllowed.Value;
        // Re-serijalizacija features u JSON kolonu nakon update-a
        apartment.Features = ApartmentFeaturesHelper.Serialize(
            apartment.IsFurnished, apartment.HasBalcony, apartment.HasElevator,
            apartment.HasParking, apartment.HasInternet, apartment.HasAirCondition,
            apartment.IsPetFriendly, apartment.IsSmokingAllowed);
        if (updateDto.DepositAmount.HasValue) apartment.DepositAmount = updateDto.DepositAmount.Value;
        if (updateDto.MinimumStayMonths.HasValue) apartment.MinimumStayMonths = updateDto.MinimumStayMonths.Value;
        if (updateDto.MaximumStayMonths.HasValue) apartment.MaximumStayMonths = updateDto.MaximumStayMonths.Value;
        if (updateDto.IsImmediatelyAvailable.HasValue) apartment.IsImmediatelyAvailable = updateDto.IsImmediatelyAvailable.Value;
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (updateDto.IsLookingForRoommate.HasValue)
            Lander.src.Modules.Listings.Services.RoommateWantedService.ApplyFromLandlord(apartment, updateDto.IsLookingForRoommate.Value, apartment.LandlordId);
        if (updateDto.ContactPhone != null) apartment.ContactPhone = updateDto.ContactPhone;
        apartment.ModifiedByGuid = callerGuid;
        apartment.ModifiedDate = now;
        if (updateDto.ImageUrls != null && updateDto.ImageUrls.Any())
        {
            var existingImages = apartment.ApartmentImages.Where(img => !img.IsDeleted).ToList();
            foreach (var img in existingImages)
            {
                img.IsDeleted = true;
                img.ModifiedByGuid = callerGuid;
                img.ModifiedDate = now;
            }
            var newImages = updateDto.ImageUrls
                .Select(ToImageStorageKey)
                .Where(key => key is not null)
                .Select((key, index) => new ApartmentImage
                {
                    ApartmentId = apartment.ApartmentId,
                    BlobPath = key,
                    ThumbnailPath = ImageThumbnailFactory.DeriveThumbnailKey(key!),
                    DisplayOrder = index,
                    IsPrimary = index == 0,
                    CreatedByGuid = callerGuid,
                    CreatedDate = now,
                    ModifiedByGuid = callerGuid,
                    ModifiedDate = now
                }).ToList();
            _context.ApartmentImages.AddRange(newImages);
        }
        // The text changed: the old vector no longer says what the listing says. Until the new one is made
        // (right after saving, or by the recurring job) the listing is left out of semantic search.
        var textChanged = Lander.src.Modules.Listings.Services.ApartmentEmbeddingService.TextOf(apartment) != textBefore;
        if (textChanged)
        {
            apartment.DescriptionVector = null;
            apartment.EmbeddingModel = null;
        }
        await _context.RunInTransactionAsync(async () =>
        {
            await _context.SaveEntitiesAsync();
                    });
        await InvalidateApartmentCachesAsync();
        _auditLog.Log("UpdateApartment", "Apartment", apartmentId, currentUserGuid);
        if (textChanged)
            _scheduler.Enqueue<Lander.src.Modules.Listings.Services.ApartmentEmbeddingService>(s => s.EmbedAsync(apartmentId));

        // Alert saved-search users when the rent was lowered.
        if (apartment.IsActive && apartment.Rent < oldRent)
            await _notificationService.NotifyPriceDropMatchesAsync(BuildAlertContext(apartment), oldRent);

        return new ApartmentDto
        {
            ApartmentId = apartment.ApartmentId,
            Title = apartment.Title,
            Rent = apartment.Rent,
            Price = apartment.Price,
            Address = apartment.Address,
            City = apartment.City ?? string.Empty,
            Latitude = apartment.Latitude,
            Longitude = apartment.Longitude,
            SizeSquareMeters = apartment.SizeSquareMeters,
            ApartmentType = apartment.ApartmentType,
            ListingType = apartment.ListingType,
            IsFurnished = apartment.IsFurnished,
            IsImmediatelyAvailable = apartment.IsImmediatelyAvailable
        };
    }

    // .NET 10 Feature: Vector Search implementation

    // Converts a submitted image reference (an absolute URL returned by our upload endpoint, or
    // an already-relative storage key) into a safe container-relative blob key — or null if invalid.
    //
    // Security: every URL we serve is REBUILT from the configured media base (see IImageUrlBuilder),
    // so the host in the submitted value is never used. We only extract/validate the path. This makes
    // the old host-spoofing phishing vector (e.g. "https://evil.com/.../x.jpg") impossible: such a
    // value either fails to match our container segment (rejected) or is reduced to a harmless key
    // that we resolve against our own storage.
    private static readonly string[] AllowedImageExtensions = [".webp", ".png", ".jpg", ".jpeg"];

    private static string? ToImageStorageKey(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return null;
        if (reference.Contains("..")) return null;

        var value = reference.Trim();

        // Drop query/fragment (e.g. SAS tokens) before extracting the key.
        var cut = value.IndexOfAny(['?', '#']);
        if (cut >= 0) value = value[..cut];

        // Extract everything after the container segment "/apartments/".
        const string marker = "/" + FileStorageContainers.ApartmentImages + "/";
        var markerIdx = value.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        string key;
        if (markerIdx >= 0)
            key = value[(markerIdx + marker.Length)..];
        else if (!Uri.TryCreate(value, UriKind.Absolute, out _))
            key = value; // already a relative storage key
        else
            return null; // absolute URL that doesn't target our container

        key = key.Trim('/');
        if (key.Length == 0 || key.Contains("..")) return null;

        var ext = Path.GetExtension(key).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(ext)) return null;

        return key;
    }

    /// <summary>Builds a <see cref="ListingAlertContext"/> from the in-memory apartment entity.</summary>
    private static ListingAlertContext BuildAlertContext(Apartment apt) => new(
        ApartmentId           : apt.ApartmentId,
        Title                 : apt.Title,
        City                  : apt.City,
        Rent                  : apt.Rent,
        NumberOfRooms         : apt.NumberOfRooms,
        ApartmentType         : apt.ApartmentType,
        ListingType           : apt.ListingType,
        IsFurnished           : apt.IsFurnished,
        IsPetFriendly         : apt.IsPetFriendly,
        IsSmokingAllowed      : apt.IsSmokingAllowed,
        HasParking            : apt.HasParking,
        HasBalcony            : apt.HasBalcony,
        IsImmediatelyAvailable: apt.IsImmediatelyAvailable,
        LandlordId            : apt.LandlordId
    );

    private async Task RequireOwnerAsync(Apartment apartment)
    {
        var httpUser = _httpContextAccessor.HttpContext?.User;
        if (httpUser == null)
            throw new UnauthorizedAccessException("Authentication required.");

        // Authenticated but not the owner → 403 (ForbiddenException), not 401
        var result = await _authorizationService.AuthorizeAsync(httpUser, apartment, new ApartmentOwnerRequirement());
        if (!result.Succeeded)
            throw new Lander.src.Common.Exceptions.ForbiddenException("You do not have permission to modify this apartment.");
    }
}
