using Xunit;
using Moq;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Lander;
using Lander.src.Modules.MachineLearning.Implementation;
using Lander.src.Modules.MachineLearning.Dtos;
using Lander.src.Modules.Listings.Models;
using Lander.src.Modules.Roommates.Models;
using Lander.src.Modules.Roommates.Interfaces;
using Lander.src.Modules.Listings.Helpers;
using Lander.src.Modules.MachineLearning.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace LandlordApp.Tests.Services;

public class MachineLearningTests : IDisposable
{
    private readonly ListingsContext _listingsContext;
    private readonly RoommatesContext _roommatesContext;
    private readonly Mock<IWebHostEnvironment> _mockEnvironment;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IRoommateService> _mockRoommateService;
    private readonly string _testTempDir;

    private readonly UsersContext _usersContext;

    public MachineLearningTests()
    {
        _testTempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testTempDir);

        var listingsOptions = new DbContextOptionsBuilder<ListingsContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var roommatesOptions = new DbContextOptionsBuilder<RoommatesContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var usersOptions = new DbContextOptionsBuilder<UsersContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _listingsContext  = new ListingsContext(listingsOptions);
        _roommatesContext = new RoommatesContext(roommatesOptions);
        _usersContext     = new UsersContext(usersOptions);

        _mockEnvironment = new Mock<IWebHostEnvironment>();
        _mockEnvironment.Setup(m => m.ContentRootPath).Returns(_testTempDir);

        // Leave ML:ModelBasePath empty so PricePredictionService falls back to ContentRootPath/MLModels
        _mockConfiguration = new Mock<IConfiguration>();
        _mockConfiguration.Setup(c => c["ML:ModelBasePath"]).Returns(string.Empty);

        _mockRoommateService = new Mock<IRoommateService>();
    }

    public void Dispose()
    {
        _listingsContext.Database.EnsureDeleted();
        _roommatesContext.Database.EnsureDeleted();
        _usersContext.Database.EnsureDeleted();
        _listingsContext.Dispose();
        _roommatesContext.Dispose();
        _usersContext.Dispose();
        if (Directory.Exists(_testTempDir))
            Directory.Delete(_testTempDir, true);
    }

    private PricePredictionService Service(string? modelDir = null) => new(
        _listingsContext,
        new PriceModelStore(Config(modelDir ?? Path.Combine(_testTempDir, "model")), NullLogger<PriceModelStore>.Instance),
        NullLogger<PricePredictionService>.Instance);

    private static IConfiguration Config(string modelDir) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ML:ModelBasePath"] = modelDir }).Build();

    private static int _nextId;

    private Apartment Rental(decimal rent, int size, string city = "Beograd", bool furnished = false,
        ListingType type = ListingType.Rent, bool active = true)
    {
        var id = Interlocked.Increment(ref _nextId);
        var apartment = new Apartment
        {
            ApartmentId = id,
            Title = $"Stan {id}",
            Address = $"Ulica {id}",
            City = city,
            Rent = rent,
            SizeSquareMeters = size,
            NumberOfRooms = 2,
            IsActive = active,
            ListingType = type,
            ApartmentType = ApartmentType.TwoRoom,
            Features = ApartmentFeaturesHelper.Serialize(furnished, false, false, false, false, false, false, false),
        };
        _listingsContext.Apartments.Add(apartment);
        return apartment;
    }

    // ─── Estimate from similar listings (while there is little data) ──────────

    [Fact]
    public async Task Estimate_UsesTheRentPerSquareMetreOfTheSameCity_WithTheMiddleHalfAsTheRange()
    {
        // Belgrade: 8, 9, 10, 11, 12 €/m²; Novi Sad is much dearer and must not count.
        foreach (var perM2 in new[] { 8, 9, 10, 11, 12 }) Rental(perM2 * 50, 50, "Beograd");
        foreach (var perM2 in new[] { 30, 30, 30, 30, 30 }) Rental(perM2 * 50, 50, "Novi Sad");
        await _listingsContext.SaveChangesAsync();

        var result = await Service().PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 60, City = "beograd" });

        result.Method.Should().Be(PriceEstimateMethods.Comparables);
        result.SameCity.Should().BeTrue();
        result.BasedOnCount.Should().Be(5);
        result.PredictedPrice.Should().Be(600m);   // 10 €/m² × 60
        result.PriceLow.Should().Be(540m);         // 9 €/m² × 60
        result.PriceHigh.Should().Be(660m);        // 11 €/m² × 60
    }

    [Fact]
    public async Task Estimate_RecognisesTheCityWithOrWithoutDiacritics()
    {
        foreach (var _ in Enumerable.Range(0, 5)) Rental(400, 40, "Niš");
        await _listingsContext.SaveChangesAsync();

        var result = await Service().PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 40, City = " NIS " });

        result.SameCity.Should().BeTrue();
        result.PredictedPrice.Should().Be(400m);
    }

    [Fact]
    public async Task Estimate_ForACityWithFewListings_UsesAllCities_AndSaysSo()
    {
        foreach (var _ in Enumerable.Range(0, 5)) Rental(500, 50, "Beograd");
        Rental(2000, 50, "Kragujevac");
        await _listingsContext.SaveChangesAsync();

        var result = await Service().PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 50, City = "Kragujevac" });

        result.Method.Should().Be(PriceEstimateMethods.Comparables);
        result.SameCity.Should().BeFalse();
        result.BasedOnCount.Should().Be(6);
    }

    [Fact]
    public async Task Estimate_LeavesOutSalesUnpublishedAndImplausiblySmallListings()
    {
        foreach (var _ in Enumerable.Range(0, 4)) Rental(500, 50);
        Rental(150_000, 50, type: ListingType.Sale);
        Rental(500, 50, active: false);
        Rental(500, 3);
        await _listingsContext.SaveChangesAsync();
        var service = Service();

        var result = await service.PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 50, City = "Beograd" });

        result.Method.Should().Be(PriceEstimateMethods.Unavailable, "only 4 real rentals remain");
        (await service.CanPredictAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Estimate_WithoutTheSize_IsNotGuessed()
    {
        foreach (var _ in Enumerable.Range(0, 5)) Rental(500, 50);
        await _listingsContext.SaveChangesAsync();

        var result = await Service().PredictPriceAsync(new PricePredictionRequestDto { City = "Beograd" });

        result.Method.Should().Be(PriceEstimateMethods.Unavailable);
        result.PredictedPrice.Should().Be(0);
    }

    // ─── The model (only with enough data, and only when it predicts well) ─────

    [Fact]
    public async Task Training_WithFewListings_DoesNotTrainOrFail_AndEstimatesStayOnSimilarListings()
    {
        foreach (var _ in Enumerable.Range(0, 20)) Rental(500, 50);
        await _listingsContext.SaveChangesAsync();
        var service = Service();

        var metrics = await service.TrainModelAsync();

        metrics.TrainingSampleCount.Should().Be(20);
        metrics.ModelInUse.Should().BeFalse();
        service.IsModelTrained().Should().BeFalse();
        (await service.CanPredictAsync()).Should().BeTrue();
        (await service.PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 50 })).Method
            .Should().Be(PriceEstimateMethods.Comparables);
    }

    [Fact]
    public async Task TrainingData_ReadsTheEquipmentFromTheFeaturesColumn()
    {
        Rental(500, 50, furnished: true);
        Rental(400, 50, furnished: false);
        await _listingsContext.SaveChangesAsync();

        var data = await Service().LoadTrainingDataAsync();

        data.Select(d => d.IsFurnished).Should().BeEquivalentTo(new[] { 1f, 0f });
    }

    [Fact]
    public async Task Model_WithEnoughGoodData_IsUsed_LearnsTheEquipment_AndIsKeptForTheNextStart()
    {
        // Rent follows size, and a furnished flat costs 150 € more: a pattern a model can learn.
        var random = new Random(7);
        for (var i = 0; i < PricePredictionService.MinSamplesForModel + 40; i++)
        {
            var size = random.Next(30, 100);
            var furnished = i % 2 == 0;
            Rental(size * 10 + (furnished ? 150 : 0) + random.Next(-15, 16), size, i % 3 == 0 ? "Novi Sad" : "Beograd", furnished);
        }
        await _listingsContext.SaveChangesAsync();
        var modelDir = Path.Combine(_testTempDir, "shared-model");
        var service = Service(modelDir);

        var metrics = await service.TrainModelAsync();

        metrics.ModelInUse.Should().BeTrue();
        metrics.RSquared.Should().BeGreaterThan(PricePredictionService.MinModelRSquared);

        // A new process (new store) finds the saved model.
        var afterRestart = Service(modelDir);
        afterRestart.IsModelTrained().Should().BeTrue();
        var plain = await afterRestart.PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 60, City = "Beograd", IsFurnished = false });
        var furnishedFlat = await afterRestart.PredictPriceAsync(new PricePredictionRequestDto { SizeSquareMeters = 60, City = "Beograd", IsFurnished = true });

        plain.Method.Should().Be(PriceEstimateMethods.Model);
        furnishedFlat.PredictedPrice.Should().BeGreaterThan(plain.PredictedPrice + 50, "furnishing is learned now");
        plain.PriceLow.Should().BeLessThan(plain.PredictedPrice);
        plain.PriceHigh.Should().BeGreaterThan(plain.PredictedPrice);
    }

    [Fact]
    public async Task GetModelMetricsAsync_BeforeAnyTraining_ReturnsEmptyMetrics()
    {
        var metrics = await Service().GetModelMetricsAsync();

        metrics.TrainingSampleCount.Should().Be(0);
        metrics.ModelInUse.Should().BeFalse();
    }

    [Theory]
    [InlineData(new[] { 10.0 }, 0.5, 10.0)]
    [InlineData(new[] { 8.0, 9.0, 10.0, 11.0, 12.0 }, 0.25, 9.0)]
    [InlineData(new[] { 1.0, 2.0 }, 0.5, 1.5)]
    public void Percentile_InterpolatesBetweenSortedValues(double[] sorted, double p, double expected)
    {
        PricePredictionService.Percentile(sorted, p).Should().BeApproximately(expected, 1e-9);
    }

    // ─── Roommate Matching ────────────────────────────────────────────────────

    [Fact]
    public async Task CalculateMatchScoreAsync_OppositeLifestyles_ShouldReturnLowerScore()
    {
        var service = new RoommateMatchingService(_roommatesContext, _usersContext);
        _roommatesContext.Roommates.Add(new Roommate { UserId = 1, Lifestyle = "Party", IsActive = true });
        _roommatesContext.Roommates.Add(new Roommate { UserId = 2, Lifestyle = "Quiet", IsActive = true });
        await _roommatesContext.SaveChangesAsync();

        var score = await service.CalculateMatchScoreAsync(1, 2);
        score.Should().BeLessThan(100);
    }

    [Fact]
    public async Task GetMatchesForUserAsync_ExcludesInactive()
    {
        var service = new RoommateMatchingService(_roommatesContext, _usersContext);
        _roommatesContext.Roommates.Add(new Roommate { UserId = 1, RoommateId = 1, IsActive = true });
        _roommatesContext.Roommates.Add(new Roommate { UserId = 2, RoommateId = 2, IsActive = false });
        await _roommatesContext.SaveChangesAsync();

        var matches = await service.GetMatchesForUserAsync(1);
        matches.Should().BeEmpty();
    }

    [Fact]
    public async Task GetMatchesForUserAsync_ExcludesPeopleWhoAlreadyAgreedToBeRoommates()
    {
        var service = new RoommateMatchingService(_roommatesContext, _usersContext);
        _roommatesContext.Roommates.AddRange(
            new Roommate { UserId = 1, RoommateId = 1, IsActive = true },
            new Roommate { UserId = 2, RoommateId = 2, IsActive = true },   // paired up with user 9
            new Roommate { UserId = 3, RoommateId = 3, IsActive = true },   // only proposed to: still free
            new Roommate { UserId = 4, RoommateId = 4, IsActive = true });  // paired up, but the pairing ended
        _roommatesContext.Pairings.AddRange(
            new RoommatePairing { RequesterUserId = 9, PartnerUserId = 2, Status = PairingStatus.Accepted },
            new RoommatePairing { RequesterUserId = 3, PartnerUserId = 8, Status = PairingStatus.Pending },
            new RoommatePairing { RequesterUserId = 4, PartnerUserId = 7, Status = PairingStatus.Ended });
        await _roommatesContext.SaveChangesAsync();

        var matches = await service.GetMatchesForUserAsync(1);

        matches.Select(m => m.RoommateId).Should().BeEquivalentTo(new[] { 3, 4 });
    }

    [Fact]
    public async Task Matching_ScoresEveryCandidate_SoTheBestIsFoundAmongMany()
    {
        var service = new RoommateMatchingService(_roommatesContext, _usersContext);
        _roommatesContext.Roommates.Add(new Roommate { UserId = 1, RoommateId = 1, IsActive = true, Lifestyle = "quiet", Cleanliness = "veryClean", SmokingAllowed = false, PetFriendly = false });
        for (var i = 2; i <= 80; i++)
            _roommatesContext.Roommates.Add(new Roommate { UserId = i, RoommateId = i, IsActive = true, Lifestyle = "social", Cleanliness = "moderate", SmokingAllowed = true, PetFriendly = true });
        // The one ideal match is the oldest profile: an arbitrary first 50 would have missed it.
        _roommatesContext.Roommates.Add(new Roommate { UserId = 999, RoommateId = 999, IsActive = true, Lifestyle = "quiet", Cleanliness = "veryClean", SmokingAllowed = false, PetFriendly = false, CreatedDate = new DateTime(2020, 1, 1) });
        _usersContext.Users.Add(new Lander.src.Modules.Users.Domain.Aggregates.RolesAggregate.User { UserId = 999, FirstName = "Ana", LastName = "A", Email = "ana@test.com", Password = "hash" });
        await _roommatesContext.SaveChangesAsync();
        await _usersContext.SaveChangesAsync();

        var matches = await service.GetMatchesForUserAsync(1, topN: 3);

        matches.First().RoommateId.Should().Be(999);
    }

    [Theory]
    [InlineData("Beograd", "Novi Sad", 0f)]
    [InlineData("Beograd", "beograd", 1f)]
    [InlineData("Niš", "Nis", 1f)]
    [InlineData("Beograd", "Beograd, Vračar", 0.7f)]
    public void Location_ComparesPlacesNotLetters(string a, string b, float expected)
    {
        RoommateMatchingService.LocationSimilarity(a, b).Should().Be(expected);
    }

    [Theory]
    [InlineData("veryClean", "veryClean", 1f)]
    [InlineData("veryClean", "clean", 0.5f)]
    [InlineData("veryClean", "moderate", 0f)]
    public void Cleanliness_IsAScaleOfSteps(string a, string b, float expected)
    {
        RoommateMatchingService.CleanlinessSimilarity(a, b).Should().Be(expected);
    }

    [Theory]
    [InlineData("quiet", "quiet", 1f)]
    [InlineData("quiet", "mixed", 0.6f)]
    [InlineData("quiet", "social", 0f)]
    public void Lifestyle_MixedGetsAlongWithBoth(string a, string b, float expected)
    {
        RoommateMatchingService.LifestyleSimilarity(a, b).Should().Be(expected);
    }

    [Fact]
    public async Task TheSameProfession_NeverLowersTheScore()
    {
        var service = new RoommateMatchingService(_roommatesContext, _usersContext);
        _roommatesContext.Roommates.AddRange(
            new Roommate { UserId = 1, RoommateId = 1, IsActive = true, Lifestyle = "quiet" },
            new Roommate { UserId = 2, RoommateId = 2, IsActive = true, Lifestyle = "quiet" },
            new Roommate { UserId = 3, RoommateId = 3, IsActive = true, Lifestyle = "quiet", Profession = "Student" },
            new Roommate { UserId = 4, RoommateId = 4, IsActive = true, Lifestyle = "quiet", Profession = "Student" });
        await _roommatesContext.SaveChangesAsync();

        var withoutProfession = await service.CalculateMatchScoreAsync(1, 2);
        var sameProfession = await service.CalculateMatchScoreAsync(3, 4);

        sameProfession.Should().BeGreaterThanOrEqualTo(withoutProfession);
    }
}
