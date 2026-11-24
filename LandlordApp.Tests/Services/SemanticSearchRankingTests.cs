using FluentAssertions;
using Lander.src.Modules.Listings.Services;

namespace LandlordApp.Tests.Services;

public class SemanticSearchRankingTests
{
    private static float[] Unit(params float[] v)
    {
        var length = MathF.Sqrt(v.Sum(x => x * x));
        return v.Select(x => x / length).ToArray();
    }

    [Fact]
    public void Rank_PutsTheMostSimilarFirst_AndLeavesOutTheFarTail()
    {
        var query = Unit(1, 0);
        var items = new[]
        {
            (Id: 1, Vector: Unit(0.9f, 0.1f)),   // close
            (Id: 2, Vector: Unit(1, 0)),          // the same
            (Id: 3, Vector: Unit(0, 1)),          // unrelated
        };

        var ranked = SemanticSearchService.Rank(query, items, take: 10);

        ranked.Select(r => r.Id).Should().Equal(2, 1);
        ranked[0].Score.Should().BeApproximately(1f, 1e-5f);
    }

    [Fact]
    public void Rank_TakesAtMostTheAskedNumber_AndIgnoresVectorsOfAnotherSize()
    {
        var query = Unit(1, 0);
        var items = Enumerable.Range(1, 5).Select(i => (Id: i, Vector: Unit(1, 0))).Append((Id: 99, Vector: new float[] { 1, 0, 0 }));

        var ranked = SemanticSearchService.Rank(query, items, take: 3);

        ranked.Select(r => r.Id).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Vectors_SurviveTheDatabaseFormat()
    {
        var vector = new[] { 0.25f, -1.5f, 3.75f };

        ApartmentEmbeddingService.ToVector(ApartmentEmbeddingService.ToBytes(vector)).Should().Equal(vector);
    }

    [Fact]
    public void TheEmbeddedText_IsTheTitleTheCityAndTheDescription()
    {
        var apartment = new Lander.src.Modules.Listings.Models.Apartment
        {
            Title = " Svetao stan ", City = "Beograd", Description = "Velika terasa.", Address = "x",
        };

        ApartmentEmbeddingService.TextOf(apartment).Should().Be("Svetao stan. Beograd. Velika terasa.");
    }
}
