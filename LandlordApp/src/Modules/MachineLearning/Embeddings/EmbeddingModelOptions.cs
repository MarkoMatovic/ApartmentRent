namespace Lander.src.Modules.MachineLearning.Embeddings;

/// <summary>
/// "SemanticSearch" settings. The model is multilingual-e5-small (MIT licence), int8 ONNX export. Its files are
/// downloaded once into <see cref="ModelDirectory"/> and checked against the SHA-256 below, so a changed or
/// damaged download is never loaded. The URLs point at fixed commits, so the files cannot change under us.
/// </summary>
public sealed class EmbeddingModelOptions
{
    public const string Section = "SemanticSearch";

    /// <summary>False turns semantic search off (the search box is hidden). Tests run with it off.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Where the model files are kept. Empty: the user's local data folder, which on Azure App Service (Linux)
    /// is under /home, so the files survive restarts and deployments.
    /// </summary>
    public string? ModelDirectory { get; set; }

    public string ModelUrl { get; set; } =
        "https://huggingface.co/Xenova/multilingual-e5-small/resolve/761b726dd34fb83930e26aab4e9ac3899aa1fa78/onnx/model_int8.onnx";
    public string ModelSha256 { get; set; } = "4d24e2bc01a447951524466ef533e52944bf48509e6552810bcee1a2711cb02c";

    public string TokenizerUrl { get; set; } =
        "https://huggingface.co/intfloat/multilingual-e5-small/resolve/614241f622f53c4eeff9890bdc4f31cfecc418b3/tokenizer.json";
    public string TokenizerSha256 { get; set; } = "0b44a9d7b51c3c62626640cda0e2c2f70fdacdc25bbbd68038369d14ebdf4c39";

    /// <summary>Longer texts are cut; the start of a listing (title, city, first lines) carries most of it.</summary>
    public int MaxTokens { get; set; } = 256;

    public string ResolveDirectory() =>
        string.IsNullOrWhiteSpace(ModelDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
                "TuRentaj", "models", "multilingual-e5-small")
            : ModelDirectory;
}
