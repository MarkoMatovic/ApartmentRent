using System.Net;
using FluentAssertions;
using Lander;
using Lander.src.Modules.Listings.Models;
using LandlordApp.Tests.E2eTests.Infrastructure;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandlordApp.Tests.E2eTests.Tests;

/// <summary>
/// What search engines and link previews get from the server: robots.txt, sitemap.xml, and an apartment
/// page whose HTML already names the listing (or answers 404 when the listing is not public).
/// </summary>
[Collection(E2eCollection.Name)]
public class SeoE2eTests : E2eTestBase
{
    public SeoE2eTests(E2eFixture fixture) : base(fixture) { }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        // The sitemap and apartment pages are cached; earlier tests must not decide what this one sees.
        await Scope.ServiceProvider.GetRequiredService<IOutputCacheStore>().EvictByTagAsync("apartments", default);
    }

    private async Task DeactivateAsync(int apartmentId)
    {
        var db = Scope.ServiceProvider.GetRequiredService<ListingsContext>();
        var apartment = await db.Apartments.IgnoreQueryFilters().SingleAsync(a => a.ApartmentId == apartmentId);
        apartment.IsActive = false;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task RobotsTxt_IsPlainText_AndPointsToTheSitemapOnThisHost()
    {
        var response = await HttpClient.GetAsync("/robots.txt");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/plain");
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Disallow: /api/");
        body.Should().Contain("Sitemap: https://localhost/sitemap.xml");
    }

    [Fact]
    public async Task Sitemap_ListsPublicListings_ButNotInactiveOnes()
    {
        var landlord = await Data.CreateUserAsync("seo-sitemap@e2e.com", role: "TenantLandlord");
        var visible = await Data.CreateApartmentAsync(landlord.UserId, "Javni stan");
        var hidden = await Data.CreateApartmentAsync(landlord.UserId, "Skriveni stan");
        await DeactivateAsync(hidden.ApartmentId);

        var response = await HttpClient.GetAsync("/sitemap.xml");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/xml");
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain($"<loc>https://localhost/apartments/{visible.ApartmentId}</loc>");
        body.Should().NotContain($"/apartments/{hidden.ApartmentId}<");
        body.Should().Contain("<loc>https://localhost/roommates</loc>");
    }

    [Fact]
    public async Task ApartmentPage_CarriesTheListingInTheHtml()
    {
        var landlord = await Data.CreateUserAsync("seo-page@e2e.com", role: "TenantLandlord");
        var apartment = await Data.CreateApartmentAsync(landlord.UserId, "Stan kod Spensa", rent: 420m, city: "Novi Sad");
        var db = Scope.ServiceProvider.GetRequiredService<ListingsContext>();
        db.ApartmentImages.Add(new ApartmentImage
        {
            ApartmentId = apartment.ApartmentId,
            BlobPath = "https://cdn.example.test/spens.webp",
            IsPrimary = true,
        });
        await db.SaveChangesAsync();

        var response = await HttpClient.GetAsync($"/apartments/{apartment.ApartmentId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<title>Stan kod Spensa, Novi Sad | TuRentaj</title>");
        html.Should().Contain("Kirija 420 € mesečno");
        html.Should().Contain($"<link rel=\"canonical\" href=\"https://localhost/apartments/{apartment.ApartmentId}\" />");
        html.Should().Contain("<meta property=\"og:image\" content=\"https://cdn.example.test/spens.webp\" />");
        html.Should().NotContain("<title>TuRentaj – test</title>", "the default head is replaced, not repeated");
        html.Should().Contain("<div id=\"root\"></div>", "the app itself still renders the page");
    }

    [Fact]
    public async Task ApartmentPage_ForAnInactiveListing_Is404_AndNotIndexed()
    {
        var landlord = await Data.CreateUserAsync("seo-gone@e2e.com", role: "TenantLandlord");
        var apartment = await Data.CreateApartmentAsync(landlord.UserId, "Izdat stan");
        await DeactivateAsync(apartment.ApartmentId);

        var response = await HttpClient.GetAsync($"/apartments/{apartment.ApartmentId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<meta name=\"robots\" content=\"noindex\" />");
        html.Should().NotContain("Izdat stan");
        html.Should().Contain("<div id=\"root\"></div>", "the app shows its own 'not found' page");
    }

    [Fact]
    public async Task OtherAppPages_StillGetTheAppShell()
    {
        var response = await HttpClient.GetAsync("/apartments");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("<div id=\"root\"></div>");
    }
}
