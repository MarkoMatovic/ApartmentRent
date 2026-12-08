using Lander.src.Modules.ApartmentApplications.Interfaces;
using Lander.src.Modules.Billing;
using Lander.src.Modules.Reviews.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Reviews.Implementation;

public sealed class ReviewEligibility : IReviewEligibility
{
    private readonly ListingsContext _listings;
    private readonly BillingContext _billing;
    private readonly IApplicationApprovalService _approvals;

    public ReviewEligibility(ListingsContext listings, BillingContext billing, IApplicationApprovalService approvals)
    {
        _listings = listings;
        _billing = billing;
        _approvals = approvals;
    }

    public async Task<ReviewTarget?> FindApartmentAsync(int apartmentId)
    {
        // A listing that is paused (not active) still had tenants, so only deleted ones are left out.
        var apartment = await _listings.Apartments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.ApartmentId == apartmentId && !a.IsDeleted)
            .Select(a => new { a.ApartmentId, a.LandlordId })
            .FirstOrDefaultAsync();
        return apartment is null ? null : new ReviewTarget(apartment.ApartmentId, apartment.LandlordId);
    }

    public async Task<bool> HasLivedThereAsync(int userId, int apartmentId) =>
        await _approvals.HasApprovedApplicationAsync(userId, apartmentId)
        || await _billing.TenancyMembers.AsNoTracking()
            .AnyAsync(m => m.UserId == userId && m.Tenancy.ApartmentId == apartmentId);
}
