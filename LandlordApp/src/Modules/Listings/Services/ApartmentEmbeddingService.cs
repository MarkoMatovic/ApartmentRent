using System.Runtime.InteropServices;
using Lander.src.Modules.Listings.Models;
using Lander.src.Modules.MachineLearning.Embeddings;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Listings.Services;

/// <summary>
/// Gives each listing the vector of what it says, for semantic search. A listing gets it right after it is
/// created or its text changes (a background job), and the recurring "apartment-embeddings" job fills in
/// whatever is missing: listings from before, ones saved while the model was not ready yet, and every
/// listing again when the model changes.
/// </summary>
public sealed class ApartmentEmbeddingService
{
    private const int BatchSize = 100;
    private const int MaxPerRun = 2000;

    private readonly ListingsContext _db;
    private readonly ITextEmbedder _embedder;
    private readonly ILogger<ApartmentEmbeddingService> _logger;

    public ApartmentEmbeddingService(ListingsContext db, ITextEmbedder embedder, ILogger<ApartmentEmbeddingService> logger)
    {
        _db = db;
        _embedder = embedder;
        _logger = logger;
    }

    /// <summary>What is embedded: the title, the city and the description, as a visitor reads them.</summary>
    public static string TextOf(Apartment a) =>
        string.Join(". ", new[] { a.Title, a.City, a.Description }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));

    public static byte[] ToBytes(float[] vector) => MemoryMarshal.AsBytes(vector.AsSpan()).ToArray();

    public static float[] ToVector(byte[] bytes) => MemoryMarshal.Cast<byte, float>(bytes).ToArray();

    /// <summary>Embeds one listing now (after it was created or its text changed). False while the model is not ready.</summary>
    public async Task<bool> EmbedAsync(int apartmentId)
    {
        if (!_embedder.IsReady) return false;
        var apartment = await _db.Apartments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ApartmentId == apartmentId && !a.IsDeleted);
        if (apartment is null || !Embed(apartment)) return false;
        await _db.SaveChangesAsync();
        return true;
    }

    /// <summary>Embeds the listings that have no vector from the current model. Returns how many.</summary>
    public async Task<int> RunAsync()
    {
        if (!_embedder.IsReady) return 0;
        var model = _embedder.ModelId;
        var done = 0;
        while (done < MaxPerRun)
        {
            var batch = await _db.Apartments.IgnoreQueryFilters()
                .Where(a => !a.IsDeleted && (a.EmbeddingModel == null || a.EmbeddingModel != model))
                .OrderBy(a => a.ApartmentId)
                .Take(BatchSize)
                .ToListAsync();
            if (batch.Count == 0) break;

            foreach (var apartment in batch)
                if (!Embed(apartment)) return done;
            await _db.SaveChangesAsync();
            _db.ChangeTracker.Clear();
            done += batch.Count;
        }
        if (done > 0) _logger.LogInformation("Semantic search: embedded {Count} listing(s)", done);
        return done;
    }

    private bool Embed(Apartment apartment)
    {
        var vector = _embedder.Embed(TextOf(apartment), EmbeddingPurpose.Passage);
        if (vector is null) return false;
        apartment.DescriptionVector = ToBytes(vector);
        apartment.EmbeddingModel = _embedder.ModelId;
        return true;
    }
}
