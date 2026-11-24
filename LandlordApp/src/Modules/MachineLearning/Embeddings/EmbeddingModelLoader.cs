using Microsoft.Extensions.Options;

namespace Lander.src.Modules.MachineLearning.Embeddings;

/// <summary>
/// Loads the semantic search model after start-up, so the app answers requests at once while the model
/// (downloaded on the very first start) gets ready. Until then, and if loading fails, the search box is hidden.
/// A failed attempt is tried again later, a few times.
/// </summary>
public sealed class EmbeddingModelLoader : BackgroundService
{
    private static readonly TimeSpan[] Retries = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10), TimeSpan.FromHours(1)];

    private readonly E5TextEmbedder _embedder;
    private readonly EmbeddingModelOptions _options;
    private readonly ILogger<EmbeddingModelLoader> _logger;

    public EmbeddingModelLoader(E5TextEmbedder embedder, IOptions<EmbeddingModelOptions> options, ILogger<EmbeddingModelLoader> logger)
    {
        _embedder = embedder;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled) return;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _embedder.LoadAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (attempt >= Retries.Length)
                {
                    _logger.LogError(ex, "Semantic search model could not be loaded; semantic search stays off");
                    return;
                }
                _logger.LogWarning(ex, "Semantic search model could not be loaded; trying again in {Delay}", Retries[attempt]);
                await Task.Delay(Retries[attempt], stoppingToken);
            }
        }
    }
}
