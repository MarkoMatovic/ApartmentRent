using Lander.Helpers;
using Lander.src.Modules.Listings.Dtos.Dto;
using Lander.src.Modules.Listings.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Lander.src.Modules.Listings.Controllers;

public sealed record SemanticSearchStatusDto(bool Available);

public partial class ApartmentsController
{
    /// <summary>Whether semantic search can be used now (the model is loaded), so the search box is shown.</summary>
    [HttpGet(ApiActionsV1.SemanticSearchStatus, Name = nameof(ApiActionsV1.SemanticSearchStatus))]
    [AllowAnonymous]
    public ActionResult<SemanticSearchStatusDto> SemanticSearchStatus() =>
        Ok(new SemanticSearchStatusDto(HttpContext.RequestServices.GetRequiredService<SemanticSearchService>().IsAvailable));

    /// <summary>
    /// Published listings that match a description in the visitor's own words (any of the four languages),
    /// best first. 503 while the model is not ready.
    /// </summary>
    [HttpGet(ApiActionsV1.SemanticSearch, Name = nameof(ApiActionsV1.SemanticSearch))]
    [AllowAnonymous]
    [EnableRateLimiting("semantic-search")]
    public async Task<ActionResult<List<ApartmentDto>>> SemanticSearch(
        [FromQuery] string query,
        [FromQuery] string? city = null,
        [FromQuery] decimal? maxRent = null,
        [FromQuery] int topN = 12,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return BadRequest(new { error = "Query cannot be empty" });
        if (query.Length > 300)
            return BadRequest(new { error = "Query is too long" });

        var search = HttpContext.RequestServices.GetRequiredService<SemanticSearchService>();
        var results = await search.SearchAsync(new SemanticSearchRequest(query, city, maxRent, topN), ct);
        return results is null
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Semantic search is not available yet" })
            : Ok(results);
    }
}
