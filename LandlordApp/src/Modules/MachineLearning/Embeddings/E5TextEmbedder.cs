using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

namespace Lander.src.Modules.MachineLearning.Embeddings;

/// <summary>
/// multilingual-e5-small run in the app with ONNX Runtime: no paid service, nothing leaves the server.
/// Understands Serbian, English, German and Russian, and a query in one finds listings written in another.
/// One text takes a few milliseconds on one core; the model needs about 120 MB on disk and 200 MB of memory.
/// </summary>
public sealed class E5TextEmbedder : ITextEmbedder, IDisposable
{
    public const string HttpClientName = "embedding-model";
    private const string ModelFile = "model_int8.onnx";
    private const string TokenizerFile = "tokenizer.json";

    private readonly EmbeddingModelOptions _options;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<E5TextEmbedder> _logger;
    private readonly SemaphoreSlim _loading = new(1, 1);
    private InferenceSession? _session;
    private SentencePieceTokenizer? _tokenizer;
    private bool _hasTokenTypes;

    public E5TextEmbedder(IOptions<EmbeddingModelOptions> options, IHttpClientFactory http, ILogger<E5TextEmbedder> logger)
    {
        _options = options.Value;
        _http = http;
        _logger = logger;
    }

    public string ModelId => "multilingual-e5-small-int8";

    public bool IsReady => Volatile.Read(ref _session) is not null;

    /// <summary>Downloads the files when they are missing, checks them, and loads the model. Safe to call again.</summary>
    public async Task LoadAsync(CancellationToken ct)
    {
        if (IsReady) return;
        await _loading.WaitAsync(ct);
        try
        {
            if (IsReady) return;
            var dir = _options.ResolveDirectory();
            Directory.CreateDirectory(dir);
            var tokenizerPath = await EnsureFileAsync(dir, TokenizerFile, _options.TokenizerUrl, _options.TokenizerSha256, ct);
            var modelPath = await EnsureFileAsync(dir, ModelFile, _options.ModelUrl, _options.ModelSha256, ct);

            await using (var json = File.OpenRead(tokenizerPath))
                _tokenizer = SentencePieceTokenizer.CreateFromTokenizerJson(json, addBeginningOfSentence: true, addEndOfSentence: true);

            using var sessionOptions = new Microsoft.ML.OnnxRuntime.SessionOptions
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                // The B1 plan has one core; more threads would only fight the web requests for it.
                IntraOpNumThreads = 1,
                InterOpNumThreads = 1,
            };
            var session = new InferenceSession(modelPath, sessionOptions);
            _hasTokenTypes = session.InputMetadata.ContainsKey("token_type_ids");
            Volatile.Write(ref _session, session);
            _logger.LogInformation("Semantic search model {Model} loaded from {Directory}", ModelId, dir);
        }
        finally
        {
            _loading.Release();
        }
    }

    public float[]? Embed(string text, EmbeddingPurpose purpose)
    {
        var session = Volatile.Read(ref _session);
        var tokenizer = _tokenizer;
        if (session is null || tokenizer is null) return null;

        // E5 was trained with these prefixes; without them queries and listings land further apart.
        var prefixed = (purpose == EmbeddingPurpose.Query ? "query: " : "passage: ") + text;
        var ids = tokenizer.EncodeToIds(prefixed);
        var count = Math.Min(ids.Count, Math.Max(8, _options.MaxTokens));
        var inputIds = new long[count];
        for (var i = 0; i < count; i++) inputIds[i] = ids[i];
        if (count < ids.Count) inputIds[count - 1] = ids[^1]; // a cut text still ends with </s>

        var shape = new[] { 1, count };
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(inputIds, shape)),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(Enumerable.Repeat(1L, count).ToArray(), shape)),
        };
        if (_hasTokenTypes)
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(new long[count], shape)));

        using var results = session.Run(inputs);
        var hidden = results.First(r => r.Name == "last_hidden_state").AsTensor<float>();
        return MeanPoolNormalised(hidden, count);
    }

    /// <summary>The average of the token vectors, scaled to length 1 (how E5 sentence vectors are made).</summary>
    internal static float[] MeanPoolNormalised(Tensor<float> hidden, int tokens)
    {
        var dimensions = hidden.Dimensions[2];
        var vector = new float[dimensions];
        for (var t = 0; t < tokens; t++)
            for (var d = 0; d < dimensions; d++)
                vector[d] += hidden[0, t, d];

        var length = 0f;
        for (var d = 0; d < dimensions; d++) length += vector[d] * vector[d];
        length = MathF.Sqrt(length);
        if (length > 0)
            for (var d = 0; d < dimensions; d++) vector[d] /= length;
        return vector;
    }

    private async Task<string> EnsureFileAsync(string dir, string name, string url, string sha256, CancellationToken ct)
    {
        var path = Path.Combine(dir, name);
        if (File.Exists(path) && await HashAsync(path, ct) == sha256.ToLowerInvariant())
            return path;

        _logger.LogInformation("Downloading semantic search file {File}", name);
        var partial = path + ".part";
        using (var response = await _http.CreateClient(HttpClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var target = File.Create(partial);
            await source.CopyToAsync(target, ct);
        }

        var actual = await HashAsync(partial, ct);
        if (actual != sha256.ToLowerInvariant())
        {
            File.Delete(partial);
            throw new InvalidOperationException($"{name} does not match its SHA-256 (got {actual}); not loading it.");
        }
        File.Move(partial, path, overwrite: true);
        return path;
    }

    private static async Task<string> HashAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
    }

    public void Dispose()
    {
        _session?.Dispose();
        _loading.Dispose();
    }
}
