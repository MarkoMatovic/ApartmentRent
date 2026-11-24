using Lander.src.Modules.MachineLearning.Dtos;
namespace Lander.src.Modules.MachineLearning.Interfaces;
public interface IPricePredictionService
{
    Task<PricePredictionResponseDto> PredictPriceAsync(PricePredictionRequestDto request);
    Task<ModelMetricsDto> TrainModelAsync();
    Task<ModelMetricsDto> GetModelMetricsAsync();
    /// <summary>Whether estimates come from the trained model (enough data and good enough).</summary>
    bool IsModelTrained();
    /// <summary>Whether any estimate can be made: from the model, or from enough similar listings.</summary>
    Task<bool> CanPredictAsync();
}
