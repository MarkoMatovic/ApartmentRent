using System.Linq.Expressions;
using Lander.src.Modules.Listings.Models;

namespace Lander.src.Modules.Listings.Helpers;

/// <summary>
/// A tenant who lives in a rented apartment and is looking for a roommate. That is not an offer to rent the
/// apartment again, so it is public whether or not the landlord's listing is published: it shows among the
/// roommates, in the search under "roommate wanted", and the apartment page shows it as a roommate post.
/// Only the landlord or a current tenant can put the notice up and it comes down when the seeker moves out,
/// so a seeker other than the landlord is a tenant who lives there.
/// </summary>
public static class RoommatePost
{
    public static bool IsByTenant(Apartment a) =>
        a.IsLookingForRoommate && a.RoommateSoughtByUserId != null && a.RoommateSoughtByUserId != a.LandlordId;

    /// <summary>What anyone may see: a published listing, or a tenant's roommate post.</summary>
    public static readonly Expression<Func<Apartment, bool>> IsPublic = a =>
        !a.IsDeleted &&
        (a.IsActive ||
         (a.IsLookingForRoommate && a.RoommateSoughtByUserId != null && a.RoommateSoughtByUserId != a.LandlordId));
}
