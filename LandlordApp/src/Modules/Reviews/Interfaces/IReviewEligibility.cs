namespace Lander.src.Modules.Reviews.Interfaces;

/// <summary>
/// Decides whether a user may review an apartment. Only people who actually lived there may:
/// an approved application or a (current or past) place in the apartment's tenancy.
/// </summary>
public interface IReviewEligibility
{
    /// <summary>Null when the apartment exists (not deleted); otherwise its landlord is unknown.</summary>
    Task<ReviewTarget?> FindApartmentAsync(int apartmentId);

    Task<bool> HasLivedThereAsync(int userId, int apartmentId);
}

public sealed record ReviewTarget(int ApartmentId, int? LandlordId);
