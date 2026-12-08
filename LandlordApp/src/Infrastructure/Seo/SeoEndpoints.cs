using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Listings.Helpers;
using Lander.src.Modules.Listings.Models;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Infrastructure.Seo;

/// <summary>
/// What search engines and link previews (Google, Viber, WhatsApp, Facebook) need from a single-page app:
/// <c>robots.txt</c>, <c>sitemap.xml</c> with every public listing, and an apartment page whose HTML already
/// carries the listing's title, description and photo. The React app still renders the page; only the
/// head of index.html (the block between &lt;!--seo--&gt; and &lt;!--/seo--&gt;) is filled in on the server.
/// Addresses are built from the request, so they are right on whichever domain the site is opened.
/// </summary>
public static partial class SeoEndpoints
{
    private const string SiteName = "TuRentaj";
    private const int MaxSitemapListings = 45_000; // a sitemap file may list at most 50,000 addresses

    /// <summary>Public pages worth indexing. Personal pages (chat, profile, bills...) are kept out.</summary>
    internal static readonly string[] StaticPages =
    [
        "/", "/apartments", "/roommates", "/pricing", "/support",
        "/uslovi-koriscenja", "/politika-privatnosti", "/politika-kolacica", "/politika-povracaja",
    ];

    /// <summary>Pages that are private, need a sign-in, or are not content. Kept out of search results.</summary>
    internal static readonly string[] DisallowedPrefixes =
    [
        "/api/", "/hangfire", "/swagger", "/health", "/metrics", "/notificationHub", "/chatHub",
        "/chat", "/messages", "/profile", "/my-apartments", "/my-roommate", "/bills", "/applications",
        "/appointments", "/admin", "/subscription", "/moje-pretplate", "/istorija-placanja", "/payment-",
        "/saved-searches", "/analytics", "/login", "/register", "/forgot-password", "/reset-password",
        "/verify-email", "/apartments/create", "/apartments/edit", "/roommates/create", "/roommates/matches",
    ];

    public static void MapSeoEndpoints(this WebApplication app)
    {
        app.MapGet("/robots.txt", (HttpContext http) =>
            Results.Text(RobotsTxt(BaseUrl(http.Request)), "text/plain; charset=utf-8"));

        app.MapGet("/sitemap.xml", async (HttpContext http, ListingsContext db, CancellationToken ct) =>
        {
            var listings = await db.Apartments.IgnoreQueryFilters().AsNoTracking()
                .Where(RoommatePost.IsPublic)
                .OrderByDescending(a => a.ApartmentId)
                .Take(MaxSitemapListings)
                .Select(a => new SitemapListing(a.ApartmentId, a.ModifiedDate ?? a.CreatedDate))
                .ToListAsync(ct);
            return Results.Text(SitemapXml(BaseUrl(http.Request), listings), "application/xml; charset=utf-8");
        }).CacheOutput(p => p.Expire(TimeSpan.FromHours(1)).Tag("apartments"));

        app.MapGet("/apartments/{id:int}", async (
            int id, HttpContext http, ListingsContext db, IImageUrlBuilder images, IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            var indexPath = Path.Combine(env.WebRootPath ?? "", "index.html");
            if (!File.Exists(indexPath)) return Results.NotFound();
            var html = await File.ReadAllTextAsync(indexPath, ct);

            var listing = await db.Apartments.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.ApartmentId == id)
                .Where(RoommatePost.IsPublic)
                .Select(a => new
                {
                    Apartment = a,
                    Image = a.ApartmentImages
                        .Where(i => !i.IsDeleted)
                        .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).ThenBy(i => i.ImageId)
                        .Select(i => new { i.BlobPath, i.ImageUrl })
                        .FirstOrDefault(),
                })
                .FirstOrDefaultAsync(ct);

            http.Response.Headers.CacheControl = "no-cache, must-revalidate";
            if (listing is null)
            {
                // Gone or never public: the app shows its own "not found"; search engines drop the address.
                return Results.Content(WithHead(html, NotFoundHead()), "text/html; charset=utf-8",
                    statusCode: StatusCodes.Status404NotFound);
            }

            var imageUrl = listing.Image is null ? null
                : images.BuildUrl(FileStorageContainers.ApartmentImages, listing.Image.BlobPath) ?? listing.Image.ImageUrl;
            var head = ListingHead(listing.Apartment, $"{BaseUrl(http.Request)}/apartments/{id}", imageUrl);
            return Results.Content(WithHead(html, head), "text/html; charset=utf-8");
        }).CacheOutput(p => p.Expire(TimeSpan.FromMinutes(10)).SetVaryByRouteValue("id").Tag("apartments"));
    }

    internal sealed record SitemapListing(int Id, DateTime? LastModified);

    internal static string BaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}";

    internal static string RobotsTxt(string baseUrl)
    {
        var sb = new StringBuilder("User-agent: *\n");
        foreach (var prefix in DisallowedPrefixes) sb.Append("Disallow: ").Append(prefix).Append('\n');
        sb.Append("Allow: /\n\nSitemap: ").Append(baseUrl).Append("/sitemap.xml\n");
        return sb.ToString();
    }

    internal static string SitemapXml(string baseUrl, IEnumerable<SitemapListing> listings)
    {
        var sb = new StringBuilder();
        using (var xml = XmlWriter.Create(sb, new XmlWriterSettings { Indent = true, Encoding = Encoding.UTF8 }))
        {
            const string ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
            xml.WriteStartDocument();
            xml.WriteStartElement("urlset", ns);
            foreach (var page in StaticPages)
            {
                xml.WriteStartElement("url", ns);
                xml.WriteElementString("loc", ns, baseUrl + (page == "/" ? "/" : page));
                xml.WriteEndElement();
            }
            foreach (var listing in listings)
            {
                xml.WriteStartElement("url", ns);
                xml.WriteElementString("loc", ns, $"{baseUrl}/apartments/{listing.Id}");
                if (listing.LastModified is { } modified)
                    xml.WriteElementString("lastmod", ns, modified.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            xml.WriteEndDocument();
        }
        // StringBuilder output declares utf-16; the response is sent as utf-8.
        return sb.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\"");
    }

    internal static string ListingHead(Apartment a, string pageUrl, string? imageUrl)
    {
        var title = Truncate(a.Title.Trim(), 70);
        if (!string.IsNullOrWhiteSpace(a.City) && !title.Contains(a.City.Trim(), StringComparison.OrdinalIgnoreCase))
            title += $", {a.City.Trim()}";
        title += $" | {SiteName}";

        var facts = new List<string>();
        if (RoommatePost.IsByTenant(a)) facts.Add("Traži se cimer");
        else if (a.ListingType == ListingType.Sale) { if (a.Price is { } price) facts.Add($"Cena {Euros(price)}"); }
        else facts.Add($"Kirija {Euros(a.Rent)} mesečno");
        if (a.NumberOfRooms is { } rooms) facts.Add(rooms == 1 ? "1 soba" : $"{rooms} sobe");
        if (a.SizeSquareMeters is { } size) facts.Add($"{size} m²");
        if (!string.IsNullOrWhiteSpace(a.City)) facts.Add(a.City.Trim());
        var description = string.Join(" · ", facts);
        var text = Collapse(a.Description);
        if (text.Length > 0) description += ". " + text;
        description = Truncate(description, 160);

        var sb = new StringBuilder();
        sb.Append("<title>").Append(Encode(title)).Append("</title>\n");
        Meta(sb, "name", "description", description);
        sb.Append("  <link rel=\"canonical\" href=\"").Append(Encode(pageUrl)).Append("\" />\n");
        Meta(sb, "property", "og:type", "website");
        Meta(sb, "property", "og:site_name", SiteName);
        Meta(sb, "property", "og:title", title);
        Meta(sb, "property", "og:description", description);
        Meta(sb, "property", "og:url", pageUrl);
        if (imageUrl is not null)
        {
            Meta(sb, "property", "og:image", imageUrl);
            Meta(sb, "name", "twitter:card", "summary_large_image");
        }
        else Meta(sb, "name", "twitter:card", "summary");
        return sb.ToString();
    }

    internal static string NotFoundHead() =>
        $"<title>Oglas nije pronađen | {SiteName}</title>\n  <meta name=\"robots\" content=\"noindex\" />\n";

    /// <summary>Puts <paramref name="head"/> in place of index.html's default SEO block.</summary>
    internal static string WithHead(string indexHtml, string head)
    {
        // A MatchEvaluator, not a replacement string: a listing title may contain "$", which a
        // replacement string would read as a group reference.
        if (SeoBlock().IsMatch(indexHtml))
            return SeoBlock().Replace(indexHtml, _ => "<!--seo-->\n  " + head + "  <!--/seo-->", 1);
        // An index.html without the block (an old build): replace just the title and add the rest.
        var withoutTitle = TitleTag().Replace(indexHtml, _ => "", 1);
        return withoutTitle.Replace("</head>", head + "</head>", StringComparison.OrdinalIgnoreCase);
    }

    private static void Meta(StringBuilder sb, string attribute, string key, string content) =>
        sb.Append("  <meta ").Append(attribute).Append("=\"").Append(key).Append("\" content=\"")
          .Append(Encode(content)).Append("\" />\n");

    /// <summary>
    /// Escapes only what HTML needs. (WebUtility.HtmlEncode would also turn letters such as "²" into
    /// numeric entities; correct, but harder to read in link previews' source.)
    /// </summary>
    private static string Encode(string value) => value
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");

    private static string Euros(decimal amount)
    {
        var format = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        format.NumberGroupSeparator = ".";
        return decimal.Round(amount, 0).ToString("#,0", format) + " €";
    }

    private static string Collapse(string? text) =>
        string.IsNullOrWhiteSpace(text) ? "" : Whitespace().Replace(text, " ").Trim();

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";

    [GeneratedRegex(@"<!--seo-->.*?<!--/seo-->", RegexOptions.Singleline)]
    private static partial Regex SeoBlock();

    [GeneratedRegex(@"<title>.*?</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
