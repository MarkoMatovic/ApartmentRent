using System.Xml.Linq;
using FluentAssertions;
using Lander.src.Infrastructure.Seo;
using Lander.src.Modules.Listings.Models;

namespace LandlordApp.Tests.Seo;

/// <summary>The pieces the SEO endpoints are built from: robots.txt, sitemap.xml and the listing's page head.</summary>
public class SeoEndpointsTests
{
    private const string Index =
        "<html><head>\n  <meta charset=\"UTF-8\" />\n  <!--seo-->\n  <title>Default</title>\n  <!--/seo-->\n</head><body></body></html>";

    private static Apartment Listing(string title = "Dvosoban stan", string? city = "Novi Sad", decimal rent = 450m) => new()
    {
        ApartmentId = 7,
        LandlordId = 3,
        Title = title,
        City = city!,
        Rent = rent,
        Address = "Bulevar 1",
        NumberOfRooms = 2,
        SizeSquareMeters = 55,
        Description = "Svetao   stan\nblizu centra.",
    };

    [Fact]
    public void RobotsTxt_KeepsPrivatePagesOut_AndPointsToTheSitemap()
    {
        var robots = SeoEndpoints.RobotsTxt("https://turentaj.example");

        robots.Should().StartWith("User-agent: *");
        robots.Should().Contain("Disallow: /api/\n");
        robots.Should().Contain("Disallow: /profile\n");
        robots.Should().Contain("Sitemap: https://turentaj.example/sitemap.xml");
    }

    [Fact]
    public void SitemapXml_ListsStaticPagesAndListings_AsUtf8()
    {
        var xml = SeoEndpoints.SitemapXml("https://turentaj.example",
        [
            new SeoEndpoints.SitemapListing(5, new DateTime(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc)),
            new SeoEndpoints.SitemapListing(9, null),
        ]);

        xml.Should().Contain("encoding=\"utf-8\"");
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var urls = XDocument.Parse(xml).Root!.Elements(ns + "url").ToList();
        var locs = urls.Select(u => u.Element(ns + "loc")!.Value).ToList();

        locs.Should().Contain("https://turentaj.example/");
        locs.Should().Contain("https://turentaj.example/apartments");
        locs.Should().Contain("https://turentaj.example/apartments/5");
        locs.Should().Contain("https://turentaj.example/apartments/9");
        urls.Single(u => u.Element(ns + "loc")!.Value.EndsWith("/5")).Element(ns + "lastmod")!.Value.Should().Be("2026-11-03");
        urls.Single(u => u.Element(ns + "loc")!.Value.EndsWith("/9")).Element(ns + "lastmod").Should().BeNull();
    }

    [Fact]
    public void ListingHead_HasTitleDescriptionCanonicalAndPreview()
    {
        var head = SeoEndpoints.ListingHead(Listing(rent: 1250m), "https://turentaj.example/apartments/7", "https://cdn.example/a.webp");

        head.Should().Contain("<title>Dvosoban stan, Novi Sad | TuRentaj</title>");
        head.Should().Contain("Kirija 1.250 € mesečno · 2 sobe · 55 m² · Novi Sad. Svetao stan blizu centra.");
        head.Should().Contain("<link rel=\"canonical\" href=\"https://turentaj.example/apartments/7\" />");
        head.Should().Contain("<meta property=\"og:image\" content=\"https://cdn.example/a.webp\" />");
        head.Should().Contain("<meta name=\"twitter:card\" content=\"summary_large_image\" />");
    }

    [Fact]
    public void ListingHead_WithoutPhoto_UsesTheSmallPreview()
    {
        var head = SeoEndpoints.ListingHead(Listing(), "https://x/apartments/7", null);

        head.Should().NotContain("og:image");
        head.Should().Contain("<meta name=\"twitter:card\" content=\"summary\" />");
    }

    [Fact]
    public void ListingHead_EncodesWhatTheOwnerTyped()
    {
        var head = SeoEndpoints.ListingHead(Listing(title: "Stan <script>alert(1)</script> \"lux\""), "https://x/apartments/7", null);

        head.Should().NotContain("<script>");
        head.Should().Contain("&lt;script&gt;");
        head.Should().Contain("&quot;lux&quot;");
    }

    [Fact]
    public void ListingHead_DoesNotRepeatTheCity_AndShortensLongTitles()
    {
        SeoEndpoints.ListingHead(Listing(title: "Stan u Novi Sad centru"), "https://x/a", null)
            .Should().Contain("<title>Stan u Novi Sad centru | TuRentaj</title>");

        var longTitle = new string('a', 120);
        var head = SeoEndpoints.ListingHead(Listing(title: longTitle, city: null), "https://x/a", null);
        head.Should().Contain("<title>" + new string('a', 69) + "… | TuRentaj</title>");
    }

    [Fact]
    public void WithHead_ReplacesOnlyTheSeoBlock_EvenWhenTheTitleHasDollarSigns()
    {
        var html = SeoEndpoints.WithHead(Index, "<title>Stan za $1 i $$ | TuRentaj</title>\n");

        html.Should().Contain("<title>Stan za $1 i $$ | TuRentaj</title>");
        html.Should().NotContain("<title>Default</title>");
        html.Should().Contain("<meta charset=\"UTF-8\" />");
        html.Should().Contain("<!--seo-->").And.Contain("<!--/seo-->");
    }

    [Fact]
    public void WithHead_OnAnOldPageWithoutTheBlock_ReplacesTheTitle()
    {
        var html = SeoEndpoints.WithHead("<html><head><title>Old</title></head><body></body></html>", "<title>New</title>\n");

        html.Should().NotContain("<title>Old</title>");
        html.Should().Contain("<title>New</title>\n</head>");
    }

    [Fact]
    public void NotFoundHead_TellsSearchEnginesToDropThePage()
    {
        SeoEndpoints.NotFoundHead().Should().Contain("<meta name=\"robots\" content=\"noindex\" />");
    }
}
