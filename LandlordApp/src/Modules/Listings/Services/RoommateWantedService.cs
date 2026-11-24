using Lander.src.Common.Exceptions;
using Lander.src.Modules.Listings.Implementation;
using Lander.src.Modules.Listings.Interfaces;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace Lander.src.Modules.Listings.Services;

/// <summary>Who lives in an apartment now. Answered by Billing, which knows the tenancies.</summary>
public interface IApartmentResidentLookup
{
    Task<bool> IsCurrentTenantAsync(int userId, int apartmentId);
}

/// <param name="ListingIsActive">False while the listing is not published: nobody sees the notice then.</param>
public sealed record RoommateWantedDto(bool IsLookingForRoommate, int? SoughtByUserId, bool ListingIsActive);

/// <summary>
/// The "a roommate is wanted here" notice on a listing. The landlord can put it up, and so can a tenant
/// who lives there (they are the one who will share the flat). It comes down when somebody moves in,
/// when the person who put it up moves out, or when the listing expires (ListingExpirationService, nightly).
/// </summary>
public interface IRoommateWantedService
{
    /// <summary>The notice as the landlord or a tenant who lives there sees it, also while the listing is not published.</summary>
    Task<RoommateWantedDto> GetAsync(int userId, int apartmentId);
    Task<RoommateWantedDto> SetAsync(int userId, int apartmentId, bool lookingForRoommate);
    /// <summary>Somebody moved in: the place is taken.</summary>
    Task ClearAsync(int apartmentId);
    /// <summary>The person who put the notice up moved out: nobody is looking any more.</summary>
    Task ClearIfSoughtByAsync(int apartmentId, IReadOnlyCollection<int> userIds);
}

public sealed class RoommateWantedService : IRoommateWantedService
{
    private readonly ListingsContext _db;
    private readonly IApartmentResidentLookup _residents;
    private readonly HybridCache _cache;
    private readonly IOutputCacheStore _outputCache;
    private readonly TimeProvider _time;

    public RoommateWantedService(
        ListingsContext db,
        IApartmentResidentLookup residents,
        HybridCache cache,
        IOutputCacheStore outputCache,
        TimeProvider time)
    {
        _db = db;
        _residents = residents;
        _cache = cache;
        _outputCache = outputCache;
        _time = time;
    }

    public async Task<RoommateWantedDto> GetAsync(int userId, int apartmentId)
    {
        var apartment = await _db.Apartments.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(a => a.ApartmentId == apartmentId && !a.IsDeleted)
            ?? throw new NotFoundException("Apartment", apartmentId);
        await EnsureLandlordOrTenantAsync(apartment, userId);
        return ToDto(apartment);
    }

    public async Task<RoommateWantedDto> SetAsync(int userId, int apartmentId, bool lookingForRoommate)
    {
        var apartment = await _db.Apartments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.ApartmentId == apartmentId && !a.IsDeleted)
            ?? throw new NotFoundException("Apartment", apartmentId);

        var isLandlord = await EnsureLandlordOrTenantAsync(apartment, userId);

        var now = _time.GetUtcNow().UtcDateTime;
        if (lookingForRoommate)
        {
            apartment.IsLookingForRoommate = true;
            apartment.RoommateSoughtByUserId = userId;
        }
        else
        {
            // A tenant can take down only their own notice; the landlord can take down any on their listing.
            if (!isLandlord && apartment.IsLookingForRoommate && apartment.RoommateSoughtByUserId != userId)
                throw new ForbiddenException("Only whoever put the notice up, or the landlord, can take it down.");
            Reset(apartment);
        }
        apartment.ModifiedDate = now;
        await _db.SaveChangesAsync();
        await InvalidateAsync();
        return ToDto(apartment);
    }

    /// <returns>True for the landlord, false for a tenant who lives there.</returns>
    private async Task<bool> EnsureLandlordOrTenantAsync(Models.Apartment apartment, int userId)
    {
        if (apartment.LandlordId == userId) return true;
        if (!await _residents.IsCurrentTenantAsync(userId, apartment.ApartmentId))
            throw new ForbiddenException("Only the landlord or a tenant who lives in the apartment can do this.");
        return false;
    }

    private static RoommateWantedDto ToDto(Models.Apartment apartment) =>
        new(apartment.IsLookingForRoommate, apartment.RoommateSoughtByUserId, apartment.IsActive);

    public async Task ClearAsync(int apartmentId)
    {
        var changed = await _db.Apartments.IgnoreQueryFilters()
            .Where(a => a.ApartmentId == apartmentId && a.IsLookingForRoommate)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.IsLookingForRoommate, false)
                .SetProperty(a => a.RoommateSoughtByUserId, (int?)null));
        if (changed > 0) await InvalidateAsync();
    }

    public async Task ClearIfSoughtByAsync(int apartmentId, IReadOnlyCollection<int> userIds)
    {
        if (userIds.Count == 0) return;
        var ids = userIds.ToList();
        var changed = await _db.Apartments.IgnoreQueryFilters()
            .Where(a => a.ApartmentId == apartmentId && a.IsLookingForRoommate
                        && a.RoommateSoughtByUserId != null && ids.Contains(a.RoommateSoughtByUserId.Value))
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.IsLookingForRoommate, false)
                .SetProperty(a => a.RoommateSoughtByUserId, (int?)null));
        if (changed > 0) await InvalidateAsync();
    }

    /// <summary>Puts the notice up or down from the landlord's own listing form.</summary>
    internal static void ApplyFromLandlord(Models.Apartment apartment, bool lookingForRoommate, int? landlordId)
    {
        if (lookingForRoommate == apartment.IsLookingForRoommate) return;
        if (!lookingForRoommate)
        {
            Reset(apartment);
            return;
        }
        apartment.IsLookingForRoommate = true;
        apartment.RoommateSoughtByUserId = landlordId;
    }

    private static void Reset(Models.Apartment apartment)
    {
        apartment.IsLookingForRoommate = false;
        apartment.RoommateSoughtByUserId = null;
    }

    private async Task InvalidateAsync()
    {
        await _outputCache.EvictByTagAsync(ApartmentService.ApartmentsTag, default);
        await _cache.RemoveByTagAsync(ApartmentService.ApartmentsTag);
    }
}
