using Lander.src.Modules.MachineLearning.Embeddings;

namespace LandlordApp.Tests.E2eTests.Infrastructure;

/// <summary>
/// Stands in for the real model in tests (which would download 120 MB): texts that share words get close
/// vectors. Enough to test storing, re-embedding, ranking and filtering; the real model's quality is checked
/// by hand. Words map to buckets with a stable hash, so results are the same on every run.
/// </summary>
public sealed class FakeTextEmbedder : ITextEmbedder
{
    private const int Dimensions = 64;

    public bool IsReady { get; set; } = true;

    public string ModelId { get; set; } = "fake-model-1";

    public float[]? Embed(string text, EmbeddingPurpose purpose)
    {
        if (!IsReady) return null;
        var vector = new float[Dimensions];
        foreach (var word in text.ToLowerInvariant().Split([' ', ',', '.', '!', '?', ':', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length < 3) continue;
            var hash = 2166136261u;
            foreach (var ch in word) hash = (hash ^ ch) * 16777619u;
            vector[hash % Dimensions] += 1;
        }
        // Something every text shares, so no vector is all zeros.
        vector[0] += 0.1f;
        var length = MathF.Sqrt(vector.Sum(v => v * v));
        for (var i = 0; i < Dimensions; i++) vector[i] /= length;
        return vector;
    }

    public void Reset()
    {
        IsReady = true;
        ModelId = "fake-model-1";
    }
}
