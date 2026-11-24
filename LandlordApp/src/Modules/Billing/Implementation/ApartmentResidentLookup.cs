using Lander.src.Modules.Billing.Models;
using Lander.src.Modules.Listings.Services;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Billing.Implementation;

/// <summary>Tells Listings who lives in an apartment: the members of its active tenancy.</summary>
public sealed class ApartmentResidentLookup : IApartmentResidentLookup
{
    private readonly BillingContext _db;

    public ApartmentResidentLookup(BillingContext db) => _db = db;

    public Task<bool> IsCurrentTenantAsync(int userId, int apartmentId) =>
        _db.TenancyMembers.AsNoTracking().AnyAsync(m =>
            m.UserId == userId && m.LeftDate == null
            && m.Tenancy.ApartmentId == apartmentId && m.Tenancy.Status == TenancyStatus.Active);
}
