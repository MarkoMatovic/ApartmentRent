using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Lander;
using Lander.src.Modules.Listings.Services;
using LandlordApp.Tests.E2eTests.Infrastructure;
using LandlordApp.Tests.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandlordApp.Tests.E2eTests.Tests;

/// <summary>
/// Semantic search end to end: listings get vectors (right away and from the recurring job), the search ranks
/// them and respects the filters, and nothing is offered while the model is not ready. The test model
/// (<see cref="FakeTextEmbedder"/>) matches shared words; the real one matches meaning.
/// </summary>
[Collection(E2eCollection.Name)]
public class SemanticSearchE2eTests : E2eTestBase
{
    public SemanticSearchE2eTests(E2eFixture fixture) : base(fixture) { }

    private FakeTextEmbedder Model => Fixture.Factory.Embedder;

    private async Task<int> ListingAsync(int landlordId, string title, string description, string city = "Beograd",
        decimal rent = 500m, bool published = true)
    {
        var apartment = await Data.CreateApartmentAsync(landlordId, title: title, rent: rent, city: city);
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments.IgnoreQueryFilters()
            .Where(a => a.ApartmentId == apartment.ApartmentId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.Description, description).SetProperty(a => a.IsActive, published));
        return apartment.ApartmentId;
    }

    private async Task<int> RunJobAsync()
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApartmentEmbeddingService>().RunAsync();
    }

    private async Task<Lander.src.Modules.Listings.Models.Apartment> StoredAsync(int id)
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(a => a.ApartmentId == id);
    }

    private async Task<List<int>> SearchAsync(string query, string extra = "")
    {
        var response = await HttpClient.GetAsync($"/api/v1/rent/semantic-search?query={Uri.EscapeDataString(query)}{extra}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.EnumerateArray().Select(a => a.GetProperty("apartmentId").GetInt32()).ToList();
    }

    [Fact]
    public async Task FindsTheListingThatSaysWhatWasAskedFor_BestFirst_AndOnlyPublishedOnes()
    {
        var landlord = await Data.CreateUserAsync("sem-landlord@test.com");
        var terrace = await ListingAsync(landlord.UserId, "Svetao stan", "velika terasa pogled park terasa");
        var garage = await ListingAsync(landlord.UserId, "Kuća", "garaža dvorište mirna ulica");
        var hidden = await ListingAsync(landlord.UserId, "Neobjavljen", "velika terasa pogled park", published: false);

        (await RunJobAsync()).Should().Be(3);

        var results = await SearchAsync("stan sa terasom i pogledom na park terasa");
        results.Should().NotBeEmpty();
        results[0].Should().Be(terrace);
        results.Should().NotContain(hidden);
        results.Should().NotContain(garage, "it is far below the best match");
    }

    [Fact]
    public async Task RespectsTheCityAndTheHighestRent()
    {
        var landlord = await Data.CreateUserAsync("sem-filters@test.com");
        var belgrade = await ListingAsync(landlord.UserId, "Stan", "terasa park", city: "Beograd", rent: 400m);
        var noviSad = await ListingAsync(landlord.UserId, "Stan", "terasa park", city: "Novi Sad", rent: 400m);
        var dear = await ListingAsync(landlord.UserId, "Stan", "terasa park", city: "Beograd", rent: 900m);
        await RunJobAsync();

        var results = await SearchAsync("terasa park", "&city=Beograd&maxRent=500");

        results.Should().Equal(belgrade);
        results.Should().NotContain([noviSad, dear]);
    }

    [Fact]
    public async Task WhileTheModelIsNotReady_TheSearchIsOffAndSaysSo()
    {
        Model.IsReady = false;

        var status = await HttpClient.GetFromJsonAsync<JsonElement>("/api/v1/rent/semantic-search/status");
        status.GetProperty("available").GetBoolean().Should().BeFalse();
        (await HttpClient.GetAsync("/api/v1/rent/semantic-search?query=terasa"))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await RunJobAsync()).Should().Be(0);

        Model.IsReady = true;
        (await HttpClient.GetFromJsonAsync<JsonElement>("/api/v1/rent/semantic-search/status"))
            .GetProperty("available").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task AnEmptyOrVeryLongQuery_IsRefused()
    {
        (await HttpClient.GetAsync("/api/v1/rent/semantic-search?query=%20")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await HttpClient.GetAsync($"/api/v1/rent/semantic-search?query={new string('a', 301)}"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ChangingTheText_DropsTheOldVector_AndTheNewOneMatchesTheNewText()
    {
        var landlord = await Data.CreateUserAsync("sem-edit@test.com");
        var id = await ListingAsync(landlord.UserId, "Stan", "garaža dvorište");
        await RunJobAsync();
        var client = CreateAuthenticatedClient(landlord.UserId, landlord.UserGuid, "TenantLandlord");

        var response = await client.PutAsJsonAsync($"/api/v1/rent/update-apartment/{id}",
            new { description = "velika terasa pogled park" });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        var changed = await StoredAsync(id);
        changed.DescriptionVector.Should().BeNull("the old vector described the old text");
        changed.EmbeddingModel.Should().BeNull();

        using (var scope = Fixture.Factory.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<ApartmentEmbeddingService>().EmbedAsync(id)).Should().BeTrue();

        (await SearchAsync("terasa park")).Should().Contain(id);
    }

    [Fact]
    public async Task ChangingSomethingElse_KeepsTheVector()
    {
        var landlord = await Data.CreateUserAsync("sem-rent@test.com");
        var id = await ListingAsync(landlord.UserId, "Stan", "terasa park");
        await RunJobAsync();
        var client = CreateAuthenticatedClient(landlord.UserId, landlord.UserGuid, "TenantLandlord");

        (await client.PutAsJsonAsync($"/api/v1/rent/update-apartment/{id}", new { rent = 450m }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await StoredAsync(id)).DescriptionVector.Should().NotBeNull();
    }

    [Fact]
    public async Task ANewModel_MakesEveryVectorAgain()
    {
        var landlord = await Data.CreateUserAsync("sem-model@test.com");
        var id = await ListingAsync(landlord.UserId, "Stan", "terasa park");
        await RunJobAsync();
        (await RunJobAsync()).Should().Be(0, "nothing is missing");

        Model.ModelId = "fake-model-2";
        (await SearchAsync("terasa park")).Should().NotContain(id, "its vector is from the old model");

        (await RunJobAsync()).Should().Be(1);
        (await StoredAsync(id)).EmbeddingModel.Should().Be("fake-model-2");
        (await SearchAsync("terasa park")).Should().Contain(id);
    }
}
