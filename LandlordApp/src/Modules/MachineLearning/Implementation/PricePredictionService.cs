using Lander.src.Common;
using Lander.src.Modules.Listings.Helpers;
using Lander.src.Modules.Listings.Models;
using Lander.src.Modules.MachineLearning.Dtos;
using Lander.src.Modules.MachineLearning.Interfaces;
using Lander.src.Modules.MachineLearning.Models;
using Lander.src.Modules.MachineLearning.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.ML;

namespace Lander.src.Modules.MachineLearning.Implementation;

/// <summary>
/// Estimates the monthly rent of an apartment, honestly about how much the estimate is worth.
///
/// While there are few listings, a model cannot learn anything real (57 listings gave R² 0.03), so the
/// estimate is the rent per m² of published rentals: the median gives the price and the middle half of
/// them gives the range, from the same city when it has enough listings. Once there are
/// <see cref="MinSamplesForModel"/> rentals and the model explains at least <see cref="MinModelRSquared"/>
/// of the prices in cross-validation, the model is used instead, with its average error as the range.
/// </summary>
public class PricePredictionService : IPricePredictionService
{
    public const int MinComparables = 5;
    public const int MinSamplesForModel = 200;
    public const double MinModelRSquared = 0.5;
    /// <summary>Listings smaller than this are left out: a typo like "3 m²" would ruin the rent per m².</summary>
    public const int MinSizeSquareMeters = 10;

    private static readonly SemaphoreSlim Training = new(1, 1);

    private readonly ListingsContext _listings;
    private readonly PriceModelStore _store;
    private readonly ILogger<PricePredictionService> _logger;

    public PricePredictionService(ListingsContext listings, PriceModelStore store, ILogger<PricePredictionService> logger)
    {
        _listings = listings;
        _store = store;
        _logger = logger;
    }

    public bool IsModelTrained() => _store.Metrics?.ModelInUse == true;

    public async Task<bool> CanPredictAsync() =>
        IsModelTrained() || await RentalsForComparison().CountAsync() >= MinComparables;

    public async Task<PricePredictionResponseDto> PredictPriceAsync(PricePredictionRequestDto request)
    {
        if (request.SizeSquareMeters is not > 0)
            return Unavailable("The size of the apartment is needed for an estimate.");

        var metrics = _store.Metrics;
        if (metrics?.ModelInUse == true && _store.Predict(ToModelInput(request)) is { } predicted && predicted > 0)
        {
            var error = (decimal)Math.Max(0, metrics.MeanAbsoluteError);
            return new PricePredictionResponseDto
            {
                PredictedPrice = RoundToTen((decimal)predicted),
                PriceLow = RoundToTen(Math.Max(0, (decimal)predicted - error)),
                PriceHigh = RoundToTen((decimal)predicted + error),
                Method = PriceEstimateMethods.Model,
                BasedOnCount = metrics.TrainingSampleCount,
                Message = "Estimated by the price model.",
            };
        }

        return await FromComparablesAsync(request.SizeSquareMeters.Value, request.City);
    }

    /// <summary>
    /// Retrains the model on the published rentals. With fewer than <see cref="MinSamplesForModel"/> it does
    /// not train (the estimate stays on similar listings) and says so in the metrics instead of failing.
    /// </summary>
    public async Task<ModelMetricsDto> TrainModelAsync()
    {
        await Training.WaitAsync();
        try
        {
            var data = await LoadTrainingDataAsync();
            if (data.Count < MinSamplesForModel)
            {
                var skipped = new ModelMetricsDto { TrainingSampleCount = data.Count, LastTrainedDate = DateTime.UtcNow };
                _store.Save(null, null, skipped);
                _logger.LogInformation(
                    "Price model not trained: {Count} rentals, {Needed} needed. Estimates use similar listings.",
                    data.Count, MinSamplesForModel);
                return skipped;
            }

            var ml = _store.Context;
            var view = ml.Data.LoadFromEnumerable(data);
            var pipeline = ml.Transforms.Categorical.OneHotEncoding("CityFeature", nameof(ApartmentPriceData.City))
                .Append(ml.Transforms.Concatenate("Features",
                    "CityFeature",
                    nameof(ApartmentPriceData.SizeSquareMeters),
                    nameof(ApartmentPriceData.NumberOfRooms),
                    nameof(ApartmentPriceData.IsFurnished),
                    nameof(ApartmentPriceData.HasBalcony),
                    nameof(ApartmentPriceData.HasParking),
                    nameof(ApartmentPriceData.HasElevator),
                    nameof(ApartmentPriceData.HasAirCondition),
                    nameof(ApartmentPriceData.HasInternet),
                    nameof(ApartmentPriceData.IsPetFriendly),
                    nameof(ApartmentPriceData.IsSmokingAllowed),
                    nameof(ApartmentPriceData.ApartmentTypeEncoded)))
                .Append(ml.Regression.Trainers.FastTree(
                    labelColumnName: "Label",
                    featureColumnName: "Features",
                    numberOfLeaves: 20,
                    minimumExampleCountPerLeaf: 10,
                    numberOfTrees: 100));

            // Five-fold cross-validation: every listing is predicted once by a model that did not see it,
            // which says far more than one small 20% test set.
            var folds = ml.Regression.CrossValidate(view, pipeline, numberOfFolds: 5, labelColumnName: "Label");
            var metrics = new ModelMetricsDto
            {
                RSquared = folds.Average(f => f.Metrics.RSquared),
                MeanAbsoluteError = folds.Average(f => f.Metrics.MeanAbsoluteError),
                MeanSquaredError = folds.Average(f => f.Metrics.MeanSquaredError),
                RootMeanSquaredError = folds.Average(f => f.Metrics.RootMeanSquaredError),
                TrainingSampleCount = data.Count,
                LastTrainedDate = DateTime.UtcNow,
            };
            metrics.ModelInUse = double.IsFinite(metrics.RSquared) && metrics.RSquared >= MinModelRSquared;

            var model = pipeline.Fit(view);
            _store.Save(model, view.Schema, metrics);
            _logger.LogInformation(
                "Price model trained on {Count} rentals: R²={R2:F3}, MAE={Mae:F0}, in use: {InUse}",
                data.Count, metrics.RSquared, metrics.MeanAbsoluteError, metrics.ModelInUse);
            return metrics;
        }
        finally
        {
            Training.Release();
        }
    }

    public Task<ModelMetricsDto> GetModelMetricsAsync() => Task.FromResult(_store.Metrics ?? new ModelMetricsDto());

    /// <summary>
    /// The published rentals as the model learns them. The equipment (furnished, balcony...) is read from the
    /// Features JSON column: on the entity those are unmapped properties and would always be false.
    /// </summary>
    public async Task<List<ApartmentPriceData>> LoadTrainingDataAsync()
    {
        var rows = await RentalsForComparison()
            .Select(a => new { a.Rent, a.SizeSquareMeters, a.NumberOfRooms, a.Features, a.City, a.ApartmentType })
            .ToListAsync();
        return rows.Select(r =>
        {
            var features = ApartmentFeaturesHelper.Deserialize(r.Features);
            return new ApartmentPriceData
            {
                SizeSquareMeters = r.SizeSquareMeters!.Value,
                NumberOfRooms = r.NumberOfRooms ?? 1,
                IsFurnished = features.IsFurnished ? 1 : 0,
                HasBalcony = features.HasBalcony ? 1 : 0,
                HasParking = features.HasParking ? 1 : 0,
                HasElevator = features.HasElevator ? 1 : 0,
                HasAirCondition = features.HasAirCondition ? 1 : 0,
                HasInternet = features.HasInternet ? 1 : 0,
                IsPetFriendly = features.IsPetFriendly ? 1 : 0,
                IsSmokingAllowed = features.IsSmokingAllowed ? 1 : 0,
                City = CityNames.Normalize(r.City),
                ApartmentTypeEncoded = (float)r.ApartmentType,
                Rent = (float)r.Rent,
            };
        }).ToList();
    }

    /// <summary>Published rentals (not sales) with a rent and a believable size.</summary>
    private IQueryable<Apartment> RentalsForComparison() =>
        _listings.Apartments.AsNoTracking()
            .Where(a => a.ListingType == ListingType.Rent
                        && a.Rent > 0
                        && a.SizeSquareMeters != null
                        && a.SizeSquareMeters >= MinSizeSquareMeters);

    private async Task<PricePredictionResponseDto> FromComparablesAsync(int size, string? city)
    {
        var rows = await RentalsForComparison()
            .Select(a => new { a.Rent, a.SizeSquareMeters, a.City })
            .ToListAsync();
        var all = rows.Select(r => (PerSquareMeter: (double)r.Rent / r.SizeSquareMeters!.Value, City: CityNames.Normalize(r.City))).ToList();

        var wanted = CityNames.Normalize(city);
        var sameCity = wanted.Length == 0 ? [] : all.Where(r => r.City == wanted).ToList();
        var useSameCity = sameCity.Count >= MinComparables;
        var basis = useSameCity ? sameCity : all;
        if (basis.Count < MinComparables)
            return Unavailable("Not enough listings yet for an estimate.");

        var perSquareMeter = basis.Select(r => r.PerSquareMeter).Order().ToArray();
        return new PricePredictionResponseDto
        {
            PredictedPrice = RoundToTen((decimal)(Percentile(perSquareMeter, 0.5) * size)),
            PriceLow = RoundToTen((decimal)(Percentile(perSquareMeter, 0.25) * size)),
            PriceHigh = RoundToTen((decimal)(Percentile(perSquareMeter, 0.75) * size)),
            Method = PriceEstimateMethods.Comparables,
            BasedOnCount = basis.Count,
            SameCity = useSameCity,
            Message = "Estimated from the rent per square metre of similar listings.",
        };
    }

    private static ApartmentPriceData ToModelInput(PricePredictionRequestDto r) => new()
    {
        SizeSquareMeters = r.SizeSquareMeters ?? 0,
        NumberOfRooms = r.NumberOfRooms ?? 1,
        IsFurnished = r.IsFurnished == true ? 1 : 0,
        HasBalcony = r.HasBalcony == true ? 1 : 0,
        HasParking = r.HasParking == true ? 1 : 0,
        HasElevator = r.HasElevator == true ? 1 : 0,
        HasAirCondition = r.HasAirCondition == true ? 1 : 0,
        HasInternet = r.HasInternet == true ? 1 : 0,
        IsPetFriendly = r.IsPetFriendly == true ? 1 : 0,
        IsSmokingAllowed = r.IsSmokingAllowed == true ? 1 : 0,
        City = CityNames.Normalize(r.City),
        ApartmentTypeEncoded = r.ApartmentType ?? 0,
    };

    /// <summary>Linear interpolation between the sorted values (the usual "type 7" percentile).</summary>
    public static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 1) return sorted[0];
        var position = p * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(lower + 1, sorted.Length - 1);
        return sorted[lower] + (position - lower) * (sorted[upper] - sorted[lower]);
    }

    private static decimal RoundToTen(decimal value) => Math.Round(value / 10m, MidpointRounding.AwayFromZero) * 10m;

    private static PricePredictionResponseDto Unavailable(string message) =>
        new() { Method = PriceEstimateMethods.Unavailable, Message = message };
}
