using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Lander;
using Lander.src.Modules.Listings.Services;
using LandlordApp.Tests.E2eTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandlordApp.Tests.E2eTests.Tests.Billing;

/// <summary>
/// The "a roommate is wanted here" notice on a listing: who can put it up, what visitors see, the search
/// filter, and that it comes down by itself (somebody moves in, the seeker moves out, the listing expires).
/// </summary>
[Collection(E2eCollection.Name)]
public class RoommateWantedE2eTests : BillingE2eBase
{
    public RoommateWantedE2eTests(E2eFixture fixture) : base(fixture) { }

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, int apartmentId, bool on) =>
        client.PutAsJsonAsync($"/api/v1/rent/{apartmentId}/roommate-wanted", new { isLookingForRoommate = on });

    private async Task<JsonElement> DetailAsync(int apartmentId) =>
        await OkAsync(await HttpClient.GetAsync($"/api/v1/rent/get-apartment?id={apartmentId}"));

    /// <summary>Straight from the database, past every cache.</summary>
    private async Task<Lander.src.Modules.Listings.Models.Apartment> StoredAsync(int apartmentId)
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(a => a.ApartmentId == apartmentId);
    }

    // ── who can put it up ─────────────────────────────────────────────────────

    [Fact]
    public async Task Landlord_PutsItUp_VisitorsSeeIt_AndMessagesGoToTheLandlord_UntilTheListingExpires()
    {
        var s = await SetupAsync("rw-landlord");
        var expires = new DateTime(DateTime.UtcNow.Year + 1, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        using (var scope = Fixture.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments.IgnoreQueryFilters()
                .Where(a => a.ApartmentId == s.ApartmentId)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.ListingExpiresAt, expires));

        var response = await SetAsync(s.Landlord.Client, s.ApartmentId, true);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await DetailAsync(s.ApartmentId);
        detail.GetProperty("isLookingForRoommate").GetBoolean().Should().BeTrue();
        detail.GetProperty("roommateSoughtByUserId").GetInt32().Should().Be(s.Landlord.Id);
        detail.GetProperty("roommateSoughtByTenant").GetBoolean().Should().BeFalse();
        detail.GetProperty("roommateSoughtUntil").GetDateTime()
            .Should().BeCloseTo(expires, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task TenantWhoLivesThere_PutsItUp_AndMessagesGoToThem()
    {
        var s = await SetupAsync("rw-tenant");
        await CreateTenancyAsync(s, tenants: s.Ana.Id);

        (await SetAsync(s.Ana.Client, s.ApartmentId, true)).StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await DetailAsync(s.ApartmentId);
        detail.GetProperty("isLookingForRoommate").GetBoolean().Should().BeTrue();
        detail.GetProperty("roommateSoughtByUserId").GetInt32().Should().Be(s.Ana.Id);
        detail.GetProperty("roommateSoughtByName").GetString().Should().Be("Ana Anić");
        detail.GetProperty("roommateSoughtByTenant").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task SomebodyWhoDoesNotLiveThere_Returns403_AndNothingChanges()
    {
        var s = await SetupAsync("rw-stranger");

        (await SetAsync(s.Stranger.Client, s.ApartmentId, true)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        // An approved applicant who has not moved in does not live there either.
        (await SetAsync(s.Ana.Client, s.ApartmentId, true)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeFalse();
    }

    [Fact]
    public async Task Tenant_CannotTakeDownTheLandlordsNotice_ButTheLandlordCanTakeDownTheTenants()
    {
        var s = await SetupAsync("rw-down");
        await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await SetAsync(s.Landlord.Client, s.ApartmentId, true);

        (await SetAsync(s.Ana.Client, s.ApartmentId, false)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeTrue();

        await SetAsync(s.Ana.Client, s.ApartmentId, true);
        (await SetAsync(s.Landlord.Client, s.ApartmentId, false)).StatusCode.Should().Be(HttpStatusCode.OK);

        var stored = await StoredAsync(s.ApartmentId);
        stored.IsLookingForRoommate.Should().BeFalse();
        stored.RoommateSoughtByUserId.Should().BeNull();
    }

    [Fact]
    public async Task LandlordsListingForm_PutsItUpInTheLandlordsName()
    {
        var s = await SetupAsync("rw-form");

        var response = await s.Landlord.Client.PutAsJsonAsync($"/api/v1/rent/update-apartment/{s.ApartmentId}",
            new { isLookingForRoommate = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var stored = await StoredAsync(s.ApartmentId);
        stored.IsLookingForRoommate.Should().BeTrue();
        stored.RoommateSoughtByUserId.Should().Be(s.Landlord.Id);
    }

    // ── while the listing is not published ──────────────────────────────────────

    private async Task UnpublishAsync(int apartmentId)
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments.IgnoreQueryFilters()
            .Where(a => a.ApartmentId == apartmentId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.IsActive, false));
    }

    [Fact]
    public async Task Tenant_CanPutItUpWhileTheListingIsNotPublished_AndIsToldNobodySeesItYet()
    {
        var s = await SetupAsync("rw-unpublished");
        await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await UnpublishAsync(s.ApartmentId);

        var before = await OkAsync(await s.Ana.Client.GetAsync($"/api/v1/rent/{s.ApartmentId}/roommate-wanted"));
        before.GetProperty("isLookingForRoommate").GetBoolean().Should().BeFalse();
        before.GetProperty("listingIsActive").GetBoolean().Should().BeFalse();

        var after = await OkAsync(await SetAsync(s.Ana.Client, s.ApartmentId, true));
        after.GetProperty("isLookingForRoommate").GetBoolean().Should().BeTrue();
        after.GetProperty("soughtByUserId").GetInt32().Should().Be(s.Ana.Id);
        after.GetProperty("listingIsActive").GetBoolean().Should().BeFalse();

        var stored = await StoredAsync(s.ApartmentId);
        stored.IsLookingForRoommate.Should().BeTrue();
        stored.IsActive.Should().BeFalse("putting the notice up does not publish the landlord's listing");
    }

    [Fact]
    public async Task OnlyTheLandlordAndTenantsWhoLiveThere_CanSeeTheNoticeOfAnUnpublishedListing()
    {
        var s = await SetupAsync("rw-unpublished-read");
        await UnpublishAsync(s.ApartmentId);

        (await s.Stranger.Client.GetAsync($"/api/v1/rent/{s.ApartmentId}/roommate-wanted"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await s.Landlord.Client.GetAsync($"/api/v1/rent/{s.ApartmentId}/roommate-wanted"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TenantsRoommatePost_InARentedApartment_IsPublicWithoutTheListing_ButNotOpenForRent()
    {
        var s = await SetupAsync("rw-post");
        await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await UnpublishAsync(s.ApartmentId);
        await SetAsync(s.Ana.Client, s.ApartmentId, true);

        var detail = await DetailAsync(s.ApartmentId);
        detail.GetProperty("isActive").GetBoolean().Should().BeFalse();
        detail.GetProperty("roommateSoughtByTenant").GetBoolean().Should().BeTrue();
        detail.GetProperty("roommateSoughtByUserId").GetInt32().Should().Be(s.Ana.Id);

        var wanted = await OkAsync(await HttpClient.GetAsync("/api/v1/rent/get-all-apartments?isLookingForRoommate=true&pageSize=100"));
        var card = wanted.GetProperty("items").EnumerateArray().Single(a => a.GetProperty("apartmentId").GetInt32() == s.ApartmentId);
        card.GetProperty("roommateSoughtByTenant").GetBoolean().Should().BeTrue();

        var forRent = await OkAsync(await HttpClient.GetAsync("/api/v1/rent/get-all-apartments?pageSize=100"));
        forRent.GetProperty("items").EnumerateArray()
            .Should().NotContain(a => a.GetProperty("apartmentId").GetInt32() == s.ApartmentId, "the apartment is rented, not offered");
    }

    [Fact]
    public async Task UnpublishedListing_WithoutATenantsPost_StaysHidden()
    {
        var s = await SetupAsync("rw-hidden");
        await UnpublishAsync(s.ApartmentId);
        await SetAsync(s.Landlord.Client, s.ApartmentId, true);

        (await HttpClient.GetAsync($"/api/v1/rent/get-apartment?id={s.ApartmentId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var wanted = await OkAsync(await HttpClient.GetAsync("/api/v1/rent/get-all-apartments?isLookingForRoommate=true&pageSize=100"));
        wanted.GetProperty("items").EnumerateArray()
            .Should().NotContain(a => a.GetProperty("apartmentId").GetInt32() == s.ApartmentId);
    }

    [Fact]
    public async Task NightlyJob_LeavesATenantsPost_WhenTheListingExpires_AndDoesNotDeleteTheApartment()
    {
        var s = await SetupAsync("rw-post-expire");
        await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await SetAsync(s.Ana.Client, s.ApartmentId, true);
        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments.IgnoreQueryFilters()
                .Where(a => a.ApartmentId == s.ApartmentId)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.ListingExpiresAt, DateTime.UtcNow.AddDays(-30)));
        }

        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<ListingExpirationService>();
            await job.RunAsync();   // listing expires
            await job.RunAsync();   // and is long past the grace period
        }

        var stored = await StoredAsync(s.ApartmentId);
        stored.IsActive.Should().BeFalse();
        stored.IsDeleted.Should().BeFalse();
        stored.IsLookingForRoommate.Should().BeTrue();
        stored.RoommateSoughtByUserId.Should().Be(s.Ana.Id);
    }

    // ── search ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SearchFilter_ShowsOnlyListingsWhereARoommateIsWanted()
    {
        var s = await SetupAsync("rw-search");
        var other = await Data.CreateApartmentAsync(s.Landlord.Id, title: "Bez cimera", city: "Beograd");
        await SetAsync(s.Landlord.Client, s.ApartmentId, true);

        var page = await OkAsync(await HttpClient.GetAsync("/api/v1/rent/get-all-apartments?isLookingForRoommate=true&pageSize=100"));
        var ids = page.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("apartmentId").GetInt32()).ToList();

        ids.Should().Contain(s.ApartmentId).And.NotContain(other.ApartmentId);
        var all = await OkAsync(await HttpClient.GetAsync("/api/v1/rent/get-all-apartments?pageSize=100"));
        all.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("apartmentId").GetInt32())
            .Should().Contain(new[] { s.ApartmentId, other.ApartmentId });
    }

    // ── it comes down by itself ───────────────────────────────────────────────

    [Fact]
    public async Task SomebodyMovingIn_TakesItDown()
    {
        var s = await SetupAsync("rw-movein");
        var tenancy = await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await SetAsync(s.Ana.Client, s.ApartmentId, true);

        (await s.Landlord.Client.PostAsJsonAsync($"/api/v1/tenancies/{IdOf(tenancy)}/tenants", new { userId = s.Marko.Id }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeFalse();
        (await DetailAsync(s.ApartmentId)).GetProperty("isLookingForRoommate").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task RentingItOut_TakesDownTheLandlordsNotice()
    {
        var s = await SetupAsync("rw-rented");
        await SetAsync(s.Landlord.Client, s.ApartmentId, true);

        await CreateTenancyAsync(s, tenants: s.Ana.Id);

        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeFalse();
    }

    [Fact]
    public async Task TheSeekerMovingOut_TakesItDown_SomebodyElseMovingOutDoesNot()
    {
        var s = await SetupAsync("rw-moveout");
        var tenancy = await CreateTenancyAsync(s, tenants: new[] { s.Ana.Id, s.Marko.Id });
        await SetAsync(s.Ana.Client, s.ApartmentId, true);

        (await s.Marko.Client.DeleteAsync($"/api/v1/tenancies/{IdOf(tenancy)}/tenants/{s.Marko.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeTrue();

        (await s.Ana.Client.DeleteAsync($"/api/v1/tenancies/{IdOf(tenancy)}/tenants/{s.Ana.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeFalse();
    }

    [Fact]
    public async Task EndingTheTenancy_TakesDownATenantsNotice()
    {
        var s = await SetupAsync("rw-end");
        var tenancy = await CreateTenancyAsync(s, tenants: s.Ana.Id);
        await SetAsync(s.Ana.Client, s.ApartmentId, true);

        (await s.Landlord.Client.PostAsync($"/api/v1/tenancies/{IdOf(tenancy)}/end", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await StoredAsync(s.ApartmentId)).IsLookingForRoommate.Should().BeFalse();
    }

    [Fact]
    public async Task NightlyJob_TakesTheNoticeDownWithAnExpiredListing_AndLeavesTheOthers()
    {
        var s = await SetupAsync("rw-expire");
        var fresh = await Data.CreateApartmentAsync(s.Landlord.Id, title: "Svež oglas", city: "Beograd");
        await SetAsync(s.Landlord.Client, s.ApartmentId, true);
        await SetAsync(s.Landlord.Client, fresh.ApartmentId, true);
        using (var scope = Fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ListingsContext>();
            await db.Apartments.IgnoreQueryFilters()
                .Where(a => a.ApartmentId == s.ApartmentId)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.ListingExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
            await db.Apartments.IgnoreQueryFilters()
                .Where(a => a.ApartmentId == fresh.ApartmentId)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.ListingExpiresAt, DateTime.UtcNow.AddDays(20)));
        }

        using (var scope = Fixture.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ListingExpirationService>().RunAsync();

        var expired = await StoredAsync(s.ApartmentId);
        expired.IsActive.Should().BeFalse();
        expired.IsLookingForRoommate.Should().BeFalse();
        expired.RoommateSoughtByUserId.Should().BeNull();
        (await StoredAsync(fresh.ApartmentId)).IsLookingForRoommate.Should().BeTrue();
    }
}
