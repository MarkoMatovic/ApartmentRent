namespace Lander.src.Modules.MachineLearning.Embeddings;

/// <summary>What a text is, for models that embed search queries and searched texts differently (E5).</summary>
public enum EmbeddingPurpose
{
    /// <summary>What someone typed into the search.</summary>
    Query,
    /// <summary>A text that is searched, such as a listing.</summary>
    Passage,
}

/// <summary>
/// Turns text into a vector of its meaning: texts that mean similar things get vectors close together,
/// also across languages. The vectors are normalised, so their dot product is the cosine similarity.
/// </summary>
public interface ITextEmbedder
{
    /// <summary>False until the model is loaded (it is downloaded on first start), or when it could not be.</summary>
    bool IsReady { get; }

    /// <summary>Names the model, so vectors made by another model are recognised and made again.</summary>
    string ModelId { get; }

    /// <summary>The vector of <paramref name="text"/>, or null while the model is not ready.</summary>
    float[]? Embed(string text, EmbeddingPurpose purpose);
}
