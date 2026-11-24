using FluentAssertions;
using Lander.src.Modules.Listings.Services;
using Lander.src.Modules.MachineLearning.Embeddings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace LandlordApp.Tests.Services;

/// <summary>
/// The real semantic search model, on texts like our listings. It needs the model files (120 MB), which tests
/// never download: set TURENTAJ_E5_MODEL_DIR to a folder with model_int8.onnx and tokenizer.json to run it
/// (for example after changing the model or upgrading ONNX Runtime / Microsoft.ML.Tokenizers). Without the
/// variable these tests pass without checking anything.
/// </summary>
public class RealEmbeddingModelTests
{
    private static readonly string? ModelDirectory = Environment.GetEnvironmentVariable("TURENTAJ_E5_MODEL_DIR");

    private static readonly string[] Listings =
    [
        "Svetao dvosoban stan. Beograd. Velika terasa sa pogledom na park, Vračar.",
        "Kuća. Novi Sad. Dvorište i garaža za dva automobila, mirna ulica.",
        "Namešten stan. Beograd. Blizu Filozofskog fakulteta, idealan za studente.",
        "Luxury apartment. Belgrade. Balcony with a river view in the city centre.",
    ];

    private static async Task<E5TextEmbedder> LoadAsync()
    {
        // The files are already there and match their SHA-256, so nothing is downloaded.
        var embedder = new E5TextEmbedder(
            Options.Create(new EmbeddingModelOptions { ModelDirectory = ModelDirectory }),
            new Mock<IHttpClientFactory>(MockBehavior.Strict).Object,
            NullLogger<E5TextEmbedder>.Instance);
        await embedder.LoadAsync(CancellationToken.None);
        return embedder;
    }

    [Theory]
    [InlineData("smeštaj za studenta blizu fakulteta", 2)]
    [InlineData("kuća sa parkingom", 1)]
    [InlineData("apartment with a balcony", 3)]
    [InlineData("квартира для студента", 2)]
    [InlineData("Wohnung mit Garten und Garage", 1)]
    public async Task FindsTheListingThatMeansWhatWasAskedFor_InAnyLanguage(string query, int expected)
    {
        if (ModelDirectory is null) return;
        using var embedder = await LoadAsync();
        var vectors = Listings.Select((text, i) => (Id: i, Vector: embedder.Embed(text, EmbeddingPurpose.Passage)!));

        var ranked = SemanticSearchService.Rank(embedder.Embed(query, EmbeddingPurpose.Query)!, vectors, take: 4);

        ranked[0].Id.Should().Be(expected);
    }

    [Fact]
    public async Task GivesNormalisedVectors_OfTheModelsSize_AlsoForTextsLongerThanItReads()
    {
        if (ModelDirectory is null) return;
        using var embedder = await LoadAsync();

        var vector = embedder.Embed(string.Join(' ', Enumerable.Repeat("Svetao stan sa terasom.", 400)), EmbeddingPurpose.Passage)!;

        vector.Should().HaveCount(384);
        MathF.Sqrt(vector.Sum(v => v * v)).Should().BeApproximately(1f, 1e-4f);
    }
}
