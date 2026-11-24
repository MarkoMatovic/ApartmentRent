namespace Lander.src.Modules.MachineLearning.Dtos;
public class PricePredictionRequestDto
{
    public int? SizeSquareMeters { get; set; }
    public int? NumberOfRooms { get; set; }
    public bool? IsFurnished { get; set; }
    public bool? HasBalcony { get; set; }
    public bool? HasParking { get; set; }
    public bool? HasElevator { get; set; }
    public bool? HasAirCondition { get; set; }
    public bool? HasInternet { get; set; }
    public bool? IsPetFriendly { get; set; }
    public bool? IsSmokingAllowed { get; set; }
    public string? City { get; set; }
    public int? ApartmentType { get; set; } // Values mirror Listings ApartmentType: 0=Studio, 1=OneRoom, 2=TwoRoom, 3=ThreeRoom, 4=FourRoom, 5=House
}

/// <summary>How an estimate was made.</summary>
public static class PriceEstimateMethods
{
    /// <summary>The trained model (only once there are enough listings and it predicts well).</summary>
    public const string Model = "model";
    /// <summary>The rent per m² of similar listings: the middle half of them gives the range.</summary>
    public const string Comparables = "comparables";
    /// <summary>Too few listings to say anything honest.</summary>
    public const string Unavailable = "unavailable";
}

public class PricePredictionResponseDto
{
    /// <summary>The most likely monthly rent; 0 when no estimate could be made.</summary>
    public decimal PredictedPrice { get; set; }
    /// <summary>The range the rent most likely falls in.</summary>
    public decimal PriceLow { get; set; }
    public decimal PriceHigh { get; set; }
    /// <summary>One of <see cref="PriceEstimateMethods"/>.</summary>
    public string Method { get; set; } = PriceEstimateMethods.Unavailable;
    /// <summary>How many listings the estimate rests on.</summary>
    public int BasedOnCount { get; set; }
    /// <summary>True when only listings from the same city were used.</summary>
    public bool SameCity { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ModelMetricsDto
{
    public double RSquared { get; set; } // Coefficient of determination (5-fold cross-validation)
    public double MeanAbsoluteError { get; set; }
    public double MeanSquaredError { get; set; }
    public double RootMeanSquaredError { get; set; }
    public int TrainingSampleCount { get; set; }
    public DateTime? LastTrainedDate { get; set; }
    /// <summary>
    /// Whether estimates come from the model. False until there are enough listings and the model predicts
    /// well enough; until then the rent per m² of similar listings is used.
    /// </summary>
    public bool ModelInUse { get; set; }
}
