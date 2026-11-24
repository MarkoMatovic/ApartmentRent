using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Listings.Dtos.Dto;
using Lander.src.Modules.Listings.Helpers;
using Lander.src.Modules.Listings.Interfaces;
using Lander.src.Modules.MachineLearning.Embeddings;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Listings.Services;

/// <param name="Query">What the visitor described, in their own words and any of the four languages.</param>
public sealed record SemanticSearchRequest(string Query, string? City = null, decimal? MaxRent = null, int Take = 12);

/// <summary>
/// Finds published listings by meaning rather than by words ("svetao stan blizu fakulteta" also finds
/// "sunčan dvosoban stan pored Filozofskog"). The listings' vectors are compared in memory: for a few
/// thousand listings that takes milliseconds and needs no special database (vector columns need
/// SQL Server 2025).
/// </summary>
public sealed class SemanticSearchService
{
    /// <summary>
    /// Results this much less similar than the best one are left out: the model scores every listing, and
    /// the tail is noise. The scores of this model are close together, hence the small margin.
    /// </summary>
    public const float RelevanceMargin = 0.08f;
    private const int MaxTake = 30;

    private readonly ListingsContext _db;
    private readonly ITextEmbedder _embedder;
    private readonly IReviewStatsProvider _reviewStats;
    private readonly IImageUrlBuilder _imageUrls;

    public SemanticSearchService(ListingsContext db, ITextEmbedder embedder, IReviewStatsProvider reviewStats, IImageUrlBuilder imageUrls)
    {
        _db = db;
        _embedder = embedder;
        _reviewStats = reviewStats;
        _imageUrls = imageUrls;
    }

    public bool IsAvailable => _embedder.IsReady;

    /// <summary>The best matches, best first; null while the model is not ready.</summary>
    public async Task<List<ApartmentDto>?> SearchAsync(SemanticSearchRequest request, CancellationToken ct = default)
    {
        var query = request.Query.Trim();
        var queryVector = query.Length == 0 ? null : _embedder.Embed(query, EmbeddingPurpose.Query);
        if (queryVector is null) return null;

        var model = _embedder.ModelId;
        // Published listings only (the global query filter), with a vector from the current model.
        var candidates = _db.Apartments.AsNoTracking()
            .Where(a => a.DescriptionVector != null && a.EmbeddingModel == model);
        if (!string.IsNullOrWhiteSpace(request.City))
        {
            var city = request.City.Trim();
            candidates = candidates.Where(a => a.City != null && a.City.Contains(city));
        }
        if (request.MaxRent is { } maxRent)
            candidates = candidates.Where(a => a.Rent <= maxRent);

        var vectors = await candidates.Select(a => new { a.ApartmentId, a.DescriptionVector }).ToListAsync(ct);
        var ranked = Rank(queryVector, vectors.Select(v => (v.ApartmentId, ApartmentEmbeddingService.ToVector(v.DescriptionVector!))),
            Math.Clamp(request.Take, 1, MaxTake));
        if (ranked.Count == 0) return [];

        var ids = ranked.Select(r => r.Id).ToList();
        var apartments = await _db.Apartments.AsNoTracking()
            .Where(a => ids.Contains(a.ApartmentId))
            .Include(a => a.ApartmentImages)
            .AsSplitQuery()
            .ToListAsync(ct);
        var stats = await _reviewStats.GetBatchAsync(ids, ct);

        return ranked
            .Select(r => apartments.FirstOrDefault(a => a.ApartmentId == r.Id))
            .Where(a => a is not null)
            .Select(a =>
            {
                var s = stats.TryGetValue(a!.ApartmentId, out var found) ? found : null;
                return a.ToDto(s?.AverageRating, s?.ReviewCount ?? 0, urlBuilder: _imageUrls);
            })
            .ToList();
    }

    /// <summary>Most similar first, at most <paramref name="take"/>, without the tail far below the best.</summary>
    public static List<(int Id, float Score)> Rank(float[] query, IEnumerable<(int Id, float[] Vector)> items, int take)
    {
        var scored = items
            .Where(i => i.Vector.Length == query.Length)
            .Select(i => (i.Id, Score: Dot(query, i.Vector)))
            .OrderByDescending(i => i.Score)
            .ThenBy(i => i.Id)
            .Take(take)
            .ToList();
        if (scored.Count == 0) return scored;
        var floor = scored[0].Score - RelevanceMargin;
        return scored.Where(i => i.Score >= floor).ToList();
    }

    private static float Dot(float[] a, float[] b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return sum;
    }
}
