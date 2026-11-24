using System.Text.Json;
using System.Text.Json.Serialization;
using Lander.src.Modules.MachineLearning.Dtos;
using Lander.src.Modules.MachineLearning.Models;
using Microsoft.ML;

namespace Lander.src.Modules.MachineLearning.Services;

/// <summary>
/// The trained price model, loaded once per process and shared by every request. It is kept outside the
/// deployed files ("ML:ModelBasePath", by default the local data folder, which on Azure App Service is under
/// /home), so a deploy does not replace it and it does not belong in git.
/// </summary>
public sealed class PriceModelStore
{
    // v2: the city is learned by name (one-hot) and the equipment comes from the Features column.
    // A model saved by the old code has another schema and is never loaded.
    private const string ModelFile = "price-model-v2.zip";
    private const string MetricsFile = "price-model-v2-metrics.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly object _gate = new();
    private readonly ILogger<PriceModelStore> _logger;
    private bool _loaded;
    private ITransformer? _model;
    private ModelMetricsDto? _metrics;

    public PriceModelStore(IConfiguration configuration, ILogger<PriceModelStore> logger)
    {
        _logger = logger;
        Directory = ResolveDirectory(configuration["ML:ModelBasePath"]);
    }

    public MLContext Context { get; } = new(seed: 0);

    public string Directory { get; }

    public static string ResolveDirectory(string? configured) =>
        string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
                "TuRentaj", "models", "price")
            : configured;

    public ModelMetricsDto? Metrics
    {
        get { EnsureLoaded(); lock (_gate) return _metrics; }
    }

    /// <summary>The rent the model predicts, or null when there is no model in use.</summary>
    public float? Predict(ApartmentPriceData input)
    {
        EnsureLoaded();
        lock (_gate)
        {
            if (_model is null || _metrics?.ModelInUse != true) return null;
            // A prediction engine is not thread-safe; making one is cheap next to the request around it.
            using var engine = Context.Model.CreatePredictionEngine<ApartmentPriceData, ApartmentPricePrediction>(_model);
            var score = engine.Predict(input).PredictedPrice;
            return float.IsFinite(score) ? score : null;
        }
    }

    /// <summary>Keeps a newly trained model (or none, when there was too little data) and its metrics.</summary>
    public void Save(ITransformer? model, DataViewSchema? schema, ModelMetricsDto metrics)
    {
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var modelPath = Path.Combine(Directory, ModelFile);
            if (model is not null && schema is not null) Context.Model.Save(model, schema, modelPath);
            else if (File.Exists(modelPath)) File.Delete(modelPath);
            File.WriteAllText(Path.Combine(Directory, MetricsFile), JsonSerializer.Serialize(metrics, Json));
            _model = model;
            _metrics = metrics;
            _loaded = true;
        }
    }

    private void EnsureLoaded()
    {
        lock (_gate)
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                var metricsPath = Path.Combine(Directory, MetricsFile);
                if (File.Exists(metricsPath))
                    _metrics = JsonSerializer.Deserialize<ModelMetricsDto>(File.ReadAllText(metricsPath), Json);
                var modelPath = Path.Combine(Directory, ModelFile);
                if (File.Exists(modelPath))
                    _model = Context.Model.Load(modelPath, out _);
            }
            catch (Exception ex)
            {
                // A damaged file must not take the estimates down: they fall back to similar listings.
                _logger.LogWarning(ex, "Could not load the price model from {Directory}", Directory);
                _model = null;
                _metrics = null;
            }
        }
    }
}
