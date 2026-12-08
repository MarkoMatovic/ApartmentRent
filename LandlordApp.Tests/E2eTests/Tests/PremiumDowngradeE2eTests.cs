using FluentAssertions;
using Lander;
using Lander.src.Modules.Payments.Interfaces;
using Lander.src.Modules.Payments.Services;
using LandlordApp.Tests.E2eTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandlordApp.Tests.E2eTests.Tests;

/// <summary>
/// When paid analytics ends (cancelled by the user or expired), the account goes back to the role the
/// app gives people (a listing owner is TenantLandlord) and the analytics switches go off.
/// </summary>
[Collection(E2eCollection.Name)]
public class PremiumDowngradeE2eTests : E2eTestBase
{
    public PremiumDowngradeE2eTests(E2eFixture fixture) : base(fixture) { }

    private async Task<int> PremiumUserAsync(string email, string role, string analyticsUntilSql)
    {
        var user = await Data.CreateUserAsync(email, role: role);
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UsersContext>().Database.ExecuteSqlRawAsync(
            $"UPDATE [UsersRoles].[Users] SET HasPersonalAnalytics = 1, AnalyticsUntil = {analyticsUntilSql} WHERE UserId = {{0}}",
            user.UserId);
        return user.UserId;
    }

    private async Task<(string? Role, bool Analytics, DateTime? Until)> StateAsync(int userId)
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        var u = await scope.ServiceProvider.GetRequiredService<UsersContext>().Users.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new { x.UserRole!.RoleName, x.HasPersonalAnalytics, x.AnalyticsUntil })
            .SingleAsync();
        return (u.RoleName, u.HasPersonalAnalytics, u.AnalyticsUntil);
    }

    [Theory]
    [InlineData("Premium Landlord", "TenantLandlord")]
    [InlineData("Premium Tenant", "Tenant")]
    public async Task CancelAnalytics_GoesBackToTheRoleTheAppGivesPeople(string premiumRole, string expected)
    {
        var userId = await PremiumUserAsync($"cancel-{expected}@e2e.com", premiumRole, "DATEADD(day, 20, GETUTCDATE())");

        using (var scope = Fixture.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IPaymentService>().CancelAnalyticsAsync(userId);

        var state = await StateAsync(userId);
        state.Role.Should().Be(expected);
        state.Analytics.Should().BeFalse();
        state.Until.Should().BeNull();
    }

    [Fact]
    public async Task ExpiredAnalytics_GoesBackToTenantLandlord_ForAListingOwner()
    {
        var expiredId = await PremiumUserAsync("expired-owner@e2e.com", "Premium Landlord", "DATEADD(day, -1, GETUTCDATE())");
        var activeId = await PremiumUserAsync("active-owner@e2e.com", "Premium Landlord", "DATEADD(day, 5, GETUTCDATE())");

        using (var scope = Fixture.Factory.Services.CreateScope())
            await ActivatorUtilities.CreateInstance<PremiumExpirationService>(scope.ServiceProvider).RunAsync();

        var expired = await StateAsync(expiredId);
        expired.Role.Should().Be("TenantLandlord");
        expired.Analytics.Should().BeFalse();

        var active = await StateAsync(activeId);
        active.Role.Should().Be("Premium Landlord", "analytics that has not run out yet stays");
        active.Analytics.Should().BeTrue();
    }
}
