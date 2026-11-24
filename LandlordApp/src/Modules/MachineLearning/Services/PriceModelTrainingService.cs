using Lander.src.Modules.MachineLearning.Interfaces;

namespace Lander.src.Modules.MachineLearning.Services;

/// <summary>
/// Hangfire recurring job (weekly, Sunday 04:00 UTC) that retrains the price prediction model
/// on the latest listing data. With too few listings it does not train and does not fail: the
/// estimates keep using similar listings (see PricePredictionService).
/// </summary>
public sealed class PriceModelTrainingService
{
    private readonly IPricePredictionService _predictionService;
    private readonly ILogger<PriceModelTrainingService> _logger;

    public PriceModelTrainingService(
        IPricePredictionService predictionService,
        ILogger<PriceModelTrainingService> logger)
    {
        _predictionService = predictionService;
        _logger            = logger;
    }

    public async Task RunAsync()
    {
        _logger.LogInformation("Price model training started.");
        var metrics = await _predictionService.TrainModelAsync();
        _logger.LogInformation("Price model training completed. R²={R2:F4}, in use: {InUse}", metrics.RSquared, metrics.ModelInUse);
    }
}
