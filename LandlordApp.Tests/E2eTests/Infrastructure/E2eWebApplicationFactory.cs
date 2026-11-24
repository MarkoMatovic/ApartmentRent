using Lander;
using Lander.src.Modules.Communication.Interfaces;
using Lander.src.Modules.Listings.Interfaces;
using Lander.src.Infrastructure.FileStorage;
using LandlordApp.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Lander.src.Modules.Reviews.Interfaces;
using Lander.src.Modules.Reviews.proto;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using LandlordApp.Tests.IntegrationTests.Infrastructure;
using Moq;

namespace LandlordApp.Tests.E2eTests.Infrastructure;

/// <summary>
/// Full ASP.NET Core host running against a real SQL Server container.
/// External integrations (email, gRPC) are replaced with Moq mocks so that:
///   - tests can verify calls  (e.g. mock.Verify(…))
///   - side-effects are eliminated (no real emails, no gRPC calls)
///
/// Connection string is provided by <see cref="E2eFixture"/> after the container starts.
/// </summary>
public class E2eWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    // ── Exposed mocks (tests can Setup / Verify on these) ────────────────────
    public Mock<IEmailService>     MockEmail  { get; } = new();
    public Mock<IReviewFavoriteService> MockReviews  { get; } = new();
    /// <summary>Stands in for OpenStreetMap Nominatim: no test may touch the network.</summary>
    public Mock<IGeocodingService> MockGeocoding { get; } = new();
    /// <summary>File storage in memory, so tests never write into the API's wwwroot or a real blob account.</summary>
    public InMemoryFileStorage Storage { get; } = new();
    /// <summary>Stands in for the semantic search model, which would download 120 MB.</summary>
    public FakeTextEmbedder Embedder { get; } = new();

    public E2eWebApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("E2eTesting");

        // ── Override configuration ────────────────────────────────────────────
        builder.ConfigureAppConfiguration((_, cfg) =>
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // Use the Testcontainers SQL Server for ALL 12 DbContexts
                ["ConnectionStrings:DefaultConnection"]    = _connectionString,
                // Use the same JWT secret as TestJwtGenerator so auth tests work
                ["Jwt:Secret"]                             = TestJwtGenerator.TestSecret,
                ["Jwt:Issuer"]                             = TestJwtGenerator.TestIssuer,
                ["Jwt:Audience"]                           = TestJwtGenerator.TestAudience,
                // Stub values for external services (never actually called)
                ["Brevo:ApiKey"]                           = "e2e-brevo-key",
                // Minimal plans so plan-listing tests can resolve them
                ["Payments:Plans:basic:Name"]              = "Basic Plan",
                ["Payments:Plans:basic:Amount"]            = "999",
                ["Payments:Plans:basic:Currency"]          = "EUR",
                ["Payments:Plans:premium:Name"]            = "Premium Plan",
                ["Payments:Plans:premium:Amount"]          = "1999",
                ["Payments:Plans:premium:Currency"]        = "EUR",
                ["GrpcServerUrl"]                          = "http://localhost:9999",
                ["Redis:Configuration"]                    = "",   // skip Redis
                ["Security:MaxFailedLoginAttempts"]        = "5",
                ["Security:LockoutMinutes"]                = "15",
                // Never download the real semantic search model in tests
                ["SemanticSearch:Enabled"]                 = "false",
                // The price model is written here, not into the local data folder of whoever runs the tests
                ["ML:ModelBasePath"]                       = Path.Combine(Path.GetTempPath(), "turentaj-e2e-price-model", Guid.NewGuid().ToString("N")),
            }));

        builder.ConfigureServices(services =>
        {
            // ── No background services (avoid real scheduler / SignalR hubs) ──
            services.RemoveAll<IHostedService>();

            // ── Replace external integrations with mocks ──────────────────────
            services.RemoveAll<IEmailService>();
            services.AddScoped<IEmailService>(_ => MockEmail.Object);

            services.RemoveAll<IGeocodingService>();
            services.AddScoped<IGeocodingService>(_ => MockGeocoding.Object);

            services.RemoveAll<Lander.src.Modules.MachineLearning.Embeddings.ITextEmbedder>();
            services.AddSingleton<Lander.src.Modules.MachineLearning.Embeddings.ITextEmbedder>(Embedder);

            services.RemoveAll<IReviewFavoriteService>();
            services.AddScoped<IReviewFavoriteService>(_ => MockReviews.Object);

            services.RemoveAll<IFileStorageService>();
            services.AddSingleton<IFileStorageService>(Storage);

            // Default NoopGrpcClient behaviour so tests that don't care don't fail
            SetupDefaultGrpcMockBehavior();

            // ── JWT: test server is HTTP-only ─────────────────────────────────
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                opts => opts.RequireHttpsMetadata = false);
        });
    }

    // ── Mock reset (called by E2eFixture.ResetStateAsync before each test) ───

    /// <summary>Resets all mock state so tests don't bleed into each other.</summary>
    public void ResetMocks()
    {
        MockEmail.Reset();
        MockReviews.Reset();
        MockGeocoding.Reset();
        Storage.Reset();
        Embedder.Reset();
        SetupDefaultGrpcMockBehavior();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetupDefaultGrpcMockBehavior()
    {
        MockReviews.Setup(g => g.CreateFavoriteAsync(It.IsAny<CreateFavoriteRequest>()))
                .ReturnsAsync(new FavoriteResponse());
        MockReviews.Setup(g => g.CreateReviewAsync(It.IsAny<CreateReviewRequest>()))
                .ReturnsAsync(new ReviewResponse());
        MockReviews.Setup(g => g.GetReviewByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new ReviewResponse());
        MockReviews.Setup(g => g.GetReviewsByApartmentIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new GetReviewsResponse());
        MockReviews.Setup(g => g.DeleteReviewAsync(It.IsAny<int>(), It.IsAny<string>()))
                .ReturnsAsync(new DeleteResponse());
        MockReviews.Setup(g => g.DeleteFavoriteAsync(It.IsAny<int>(), It.IsAny<string>()))
                .ReturnsAsync(new DeleteResponse());
        MockReviews.Setup(g => g.GetUserFavoritesAsync(It.IsAny<int>()))
                .ReturnsAsync(new GetFavoritesResponse());
    }
}
