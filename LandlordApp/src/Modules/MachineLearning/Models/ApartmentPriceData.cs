using Microsoft.ML.Data;
namespace Lander.src.Modules.MachineLearning.Models;

/// <summary>One rented apartment as the price model sees it.</summary>
public class ApartmentPriceData
{
    public float SizeSquareMeters { get; set; }
    public float NumberOfRooms { get; set; }
    public float IsFurnished { get; set; } // 0 or 1
    public float HasBalcony { get; set; } // 0 or 1
    public float HasParking { get; set; } // 0 or 1
    public float HasElevator { get; set; } // 0 or 1
    public float HasAirCondition { get; set; } // 0 or 1
    public float HasInternet { get; set; } // 0 or 1
    public float IsPetFriendly { get; set; } // 0 or 1
    public float IsSmokingAllowed { get; set; } // 0 or 1
    /// <summary>The city, normalised (see CityNames); the model learns each city separately (one-hot).</summary>
    public string City { get; set; } = string.Empty;
    public float ApartmentTypeEncoded { get; set; }
    [ColumnName("Label")]
    public float Rent { get; set; } // what the model predicts: the monthly rent
}

public class ApartmentPricePrediction
{
    [ColumnName("Score")]
    public float PredictedPrice { get; set; }
}
