using Hangfire;
using Lander.Helpers;
using Lander.src.Infrastructure.Authorization;
using Lander.src.Infrastructure.Services;
using Microsoft.Extensions.Caching.Hybrid;
using Lander.src.Modules.Communication.Implementation;
using Lander.src.Modules.Communication.Interfaces;
using Lander.src.Modules.Communication.Services;
using Lander.src.Modules.Listings.Implementation;
using Lander.src.Modules.Listings.Interfaces;
using Lander.src.Modules.Listings.Services;
using Lander.src.Modules.Reviews.Implementation;
using Lander.src.Modules.Reviews.Interfaces;
using Lander.src.Modules.Roommates.Implementation;
using Lander.src.Modules.Roommates.Interfaces;
using Lander.src.Modules.SavedSearches.Implementation;
using Lander.src.Modules.SavedSearches.Interfaces;
using Lander.src.Modules.SearchRequests.Implementation;
using Lander.src.Modules.SearchRequests.Interfaces;
using Lander.src.Modules.Users.Domain.IRepository;
using Lander.src.Modules.Users.Domain.IService;
using Lander.src.Modules.Users.Implementation.PermissionImplementation;
using Lander.src.Modules.Users.Implementation.UserImplementation;
using Lander.src.Modules.Users.Infrastructure.Repository;
using Lander.src.Modules.Users.Interfaces.UserInterface;
using Lander.src.Modules.Users.Services;
using Lander.src.Notifications.Implementation;
using Lander.src.Notifications.Interfaces;
using Lander.src.Notifications.Services;
using Microsoft.AspNetCore.Authorization;

namespace Lander.src.Infrastructure.Extensions;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment env)
    {
        // ── Options validation (fail fast on startup with a clear message) ────────────
        // In dev/E2eTesting we don't configure Brevo or blob storage, so we only
        // enforce required-field validation in production to avoid blocking local startup.
        var isProd = !env.IsDevelopment() && !env.IsEnvironment("E2eTesting");

        // DataAnnotation validation is enforced in production only. Applying it
        // unconditionally still throws in Development the moment IOptions<>.Value is read
        // (e.g. in the EmailService constructor), which blocks local startup when Brevo /
        // Blob are intentionally left blank. Production keeps both validation + fail-fast.
        var brevo = services.AddOptions<BrevoSettings>()
            .BindConfiguration("Brevo");
        if (isProd) brevo.ValidateDataAnnotations().ValidateOnStart();

        var blob = services.AddOptions<Lander.src.Infrastructure.FileStorage.AzureBlobStorageOptions>()
            .BindConfiguration("AzureBlobStorage");
        if (isProd) blob.ValidateDataAnnotations().ValidateOnStart();

        // --- Password hashing ---
        services.AddScoped<IPasswordHashingService, PasswordHashingService>();

        // --- User sub-services (registered before UserService facade) ---
        services.AddScoped<IUserRoleUpgradeService, UserRoleUpgradeService>();
        services.AddScoped<IProfilePictureService, ProfilePictureService>();
        services.AddScoped<ITwoFactorService, TwoFactorService>();
        services.AddScoped<Lander.src.Modules.Users.Services.ProfilePictureMigrationService>();
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserProfileService, UserProfileService>();

        // --- UserService facade (depends on the three sub-services above) ---
        services.AddScoped<IUserInterface, UserService>();

        // --- RBAC ---
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<IPermissionService, PermissionService>();

        // --- Email template renderer + email service ---
        services.AddScoped<IEmailTemplateRenderer, EmailTemplateRenderer>();
        services.AddSingleton<Lander.src.Modules.Communication.Services.IBrevoEmailClient, Lander.src.Modules.Communication.Services.BrevoEmailClient>();
        services.AddScoped<IEmailService, EmailService>();
        // Sends the queued e-mails (Hangfire job).
        services.AddScoped<Lander.src.Modules.Communication.Services.EmailDeliveryJob>();

        // --- Apartment notification service ---
        services.AddScoped<IApartmentNotificationService, ApartmentNotificationService>();

        // Cross-module providers for Listings — isolate bounded context from raw DbContexts.
        services.AddScoped<IReviewStatsProvider, ReviewStatsProvider>();
        services.AddScoped<IListingsUserLookup, ListingsUserLookup>();
        services.AddScoped<Lander.src.Modules.Listings.Services.IApartmentResidentLookup, Lander.src.Modules.Billing.Implementation.ApartmentResidentLookup>();
        services.AddScoped<Lander.src.Modules.Listings.Services.IRoommateWantedService, Lander.src.Modules.Listings.Services.RoommateWantedService>();

        services.AddScoped<Lander.src.Infrastructure.Services.IAuditLogService, Lander.src.Infrastructure.Services.AuditLogService>();
        // Register ApartmentService under all three interfaces so consumers can inject
        // the narrower IApartmentQueryService / IApartmentCommandService directly.
        services.AddScoped<ApartmentService>();
        services.AddScoped<IApartmentService>(sp => sp.GetRequiredService<ApartmentService>());
        services.AddScoped<IApartmentQueryService>(sp => sp.GetRequiredService<ApartmentService>());
        services.AddScoped<IApartmentCommandService>(sp => sp.GetRequiredService<ApartmentService>());

        services.AddHostedService<Lander.src.Infrastructure.Services.DatabaseMigrationService>();
        services.AddHostedService<Lander.src.Modules.Listings.Services.ApartmentCacheWarmupService>();
        services.AddHostedService<Lander.src.Modules.Communication.Services.OutboxProcessorService>();
        // Nightly jobs migrated to Hangfire recurring jobs (registered in Program.cs).
        services.AddTransient<Lander.src.Modules.MachineLearning.Services.PriceModelTrainingService>();
        services.AddTransient<Lander.src.Modules.Communication.Services.EmailLogCleanupService>();
        services.AddTransient<Lander.src.Modules.Communication.Services.MessageRetentionService>();
        services.AddTransient<Lander.src.Modules.Listings.Services.ListingExpirationService>();
        services.AddTransient<Lander.src.Modules.Listings.Services.ApartmentGeocodingBackfillService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IRoommateService, RoommateService>();
        services.AddScoped<Lander.src.Modules.Roommates.Interfaces.IRoommatePairingService, Lander.src.Modules.Roommates.Implementation.RoommatePairingService>();
        services.AddScoped<ISearchRequestService, SearchRequestService>();
        services.AddScoped<ISavedSearchService, SavedSearchService>();
        services.AddScoped<IMessageService, MessageService>();
        services.AddScoped<Lander.src.Modules.Communication.Interfaces.IChatGroupService, Lander.src.Modules.Communication.Implementation.ChatGroupService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<Lander.src.Modules.Analytics.Interfaces.IAnalyticsService, Lander.src.Modules.Analytics.Implementation.AnalyticsService>();
        // The trained price model is loaded once and shared; the service around it is per request.
        services.AddSingleton<Lander.src.Modules.MachineLearning.Services.PriceModelStore>();
        services.AddScoped<Lander.src.Modules.MachineLearning.Interfaces.IPricePredictionService, Lander.src.Modules.MachineLearning.Implementation.PricePredictionService>();
        services.AddScoped<Lander.src.Modules.MachineLearning.Interfaces.IRoommateMatchingService, Lander.src.Modules.MachineLearning.Implementation.RoommateMatchingService>();

        // --- Neighbourhood Insights (Walk Score + OpenStreetMap Overpass) ---
        services.AddScoped<INeighbourhoodService, Lander.src.Modules.Listings.Services.NeighbourhoodService>();
        // Address → map coordinates (OpenStreetMap Nominatim: free, no key, 1 request/second).
        services.AddScoped<Lander.src.Modules.Listings.Interfaces.IGeocodingService,
                           Lander.src.Modules.Listings.Services.NominatimGeocodingService>();
        services.AddHttpClient(Lander.src.Modules.Listings.Services.NominatimGeocodingService.HttpClientName, c =>
        {
            c.BaseAddress = new Uri(configuration["Geocoding:BaseUrl"] ?? "https://nominatim.openstreetmap.org/");
            c.Timeout     = TimeSpan.FromSeconds(5);
            // Nominatim's policy requires an identifying User-Agent (set a contact in Geocoding:UserAgent).
            c.DefaultRequestHeaders.UserAgent.ParseAdd(configuration["Geocoding:UserAgent"] ?? "TuRentaj/1.0");
            c.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddHttpClient("WalkScore", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(5);
            c.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddHttpClient("Overpass", c =>
        {
            c.BaseAddress = new Uri("https://overpass-api.de/");
            c.Timeout     = TimeSpan.FromSeconds(15);
            c.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        // .NET 10 Feature: Server-Sent Events for real-time notifications
        services.AddSingleton<NotificationStreamService>();

        services.AddScoped<Lander.src.Modules.ApartmentApplications.Interfaces.IApartmentApplicationService, Lander.src.Modules.ApartmentApplications.Implementation.ApartmentApplicationService>();
        services.AddScoped<Lander.src.Modules.ApartmentApplications.Interfaces.IApplicationApprovalService, Lander.src.Modules.ApartmentApplications.Implementation.ApplicationApprovalService>();

        // --- File storage (Azure Blob in prod, local disk fallback in dev) ---
        var blobConnectionString = configuration["AzureBlobStorage:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(blobConnectionString))
            services.AddSingleton<Lander.src.Infrastructure.FileStorage.IFileStorageService,
                                  Lander.src.Infrastructure.FileStorage.AzureBlobStorageService>();
        else
            services.AddSingleton<Lander.src.Infrastructure.FileStorage.IFileStorageService,
                                  Lander.src.Infrastructure.FileStorage.LocalFileStorageService>();
        services.AddScoped<Lander.src.Infrastructure.FileStorage.IImageUrlBuilder,
                           Lander.src.Infrastructure.FileStorage.ImageUrlBuilder>();
        services.AddScoped<Lander.src.Modules.Listings.Services.ApartmentImageBlobMigrationService>();

        // Failure tracking for background loops (surfaced on /health as Degraded).
        services.AddSingleton<Lander.src.Infrastructure.Services.BackgroundWorkerHealth>();

        // --- Payments ---
        // PaymentService exposes plans/status/orders/cancel; PaymentFulfillmentService grants
        // purchases. The Paddle provider confirms charges (webhook) and calls FulfillAsync(...).
        services.AddScoped<Lander.src.Modules.Payments.Interfaces.IPaymentService,
                           Lander.src.Modules.Payments.Implementation.PaymentService>();
        services.AddScoped<Lander.src.Modules.Payments.Interfaces.IPaymentFulfillmentService,
                           Lander.src.Modules.Payments.Implementation.PaymentFulfillmentService>();
        services.AddScoped<Lander.src.Modules.Payments.Interfaces.IPaymentReversalService,
                           Lander.src.Modules.Payments.Implementation.PaymentReversalService>();
        services.AddTransient<Lander.src.Modules.Payments.Services.PremiumExpirationService>();

        // --- Paddle Billing provider ---
        services.AddOptions<Lander.src.Modules.Payments.Paddle.PaddleOptions>()
            .BindConfiguration(Lander.src.Modules.Payments.Paddle.PaddleOptions.SectionName);
        services.AddSingleton<Lander.src.Modules.Payments.Paddle.PaddleSignatureVerifier>();
        services.AddHttpClient<Lander.src.Modules.Payments.Paddle.IPaddleClient,
                               Lander.src.Modules.Payments.Paddle.PaddleClient>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(20);
            c.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        // User deletion handlers (decoupled cleanup via IUserDeletedHandler)
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.Listings.Implementation.ApartmentUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.Roommates.Implementation.RoommateUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.Communication.Implementation.MessageUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Notifications.NotificationUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.Analytics.AnalyticsUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.ApartmentApplications.ApplicationUserDeletedHandler>();
        services.AddScoped<Lander.src.Common.IUserDeletedHandler, Lander.src.Modules.Billing.Implementation.BillingUserDeletedHandler>();

        // Bills: tenancies, monthly rent, utilities, IPS QR payments
        services.AddScoped<Lander.src.Modules.Billing.Implementation.BillingPeople>();
        services.AddScoped<Lander.src.Modules.Billing.Implementation.BillingNotifier>();
        services.AddScoped<Lander.src.Modules.Billing.Implementation.ITenancyService, Lander.src.Modules.Billing.Implementation.TenancyService>();
        services.AddScoped<Lander.src.Modules.Billing.Implementation.IBillService, Lander.src.Modules.Billing.Implementation.BillService>();
        services.AddScoped<Lander.src.Modules.Billing.Implementation.BillingDailyJob>();

        // Reviews/Favorites module. Scoped because it owns a ReviewsContext — this used
        // to be a singleton gRPC client dialling GrpcServerUrl, which pointed back at
        // this same process (a loopback network hop for an in-process call).
        services.AddScoped<IReviewFavoriteService, ReviewFavoriteService>();
        services.AddScoped<Lander.src.Modules.Reviews.Interfaces.IReviewEligibility, Lander.src.Modules.Reviews.Implementation.ReviewEligibility>();

        // .NET 10 Feature: Vector Search for semantic apartment search
        // Semantic search: multilingual-e5-small run in the app (downloaded once, see EmbeddingModelOptions).
        services.Configure<Lander.src.Modules.MachineLearning.Embeddings.EmbeddingModelOptions>(
            configuration.GetSection(Lander.src.Modules.MachineLearning.Embeddings.EmbeddingModelOptions.Section));
        services.AddHttpClient(Lander.src.Modules.MachineLearning.Embeddings.E5TextEmbedder.HttpClientName,
            c => c.Timeout = TimeSpan.FromMinutes(15));
        services.AddSingleton<Lander.src.Modules.MachineLearning.Embeddings.E5TextEmbedder>();
        services.AddSingleton<Lander.src.Modules.MachineLearning.Embeddings.ITextEmbedder>(
            sp => sp.GetRequiredService<Lander.src.Modules.MachineLearning.Embeddings.E5TextEmbedder>());
        services.AddHostedService<Lander.src.Modules.MachineLearning.Embeddings.EmbeddingModelLoader>();
        services.AddScoped<Lander.src.Modules.Listings.Services.ApartmentEmbeddingService>();
        services.AddScoped<Lander.src.Modules.Listings.Services.SemanticSearchService>();

        // Appointment Booking System
        services.AddScoped<Lander.src.Modules.Appointments.Interfaces.IAppointmentService, Lander.src.Modules.Appointments.Implementation.AppointmentService>();

        services.AddScoped<TokenProvider>();
        services.AddScoped<RefreshTokenService>();
        services.AddSingleton<IJwtBlacklistService, JwtBlacklistService>();
        services.AddHttpContextAccessor();
        services.AddSingleton<Lander.src.Infrastructure.Services.AuditSaveChangesInterceptor>();

        // RBAC: Authorization Infrastructure
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, ApartmentOwnerHandler>();

        // Testable time abstraction — use FakeTimeProvider from Microsoft.Extensions.TimeProvider.Testing in tests
        services.AddSingleton(TimeProvider.System);

        // HybridCache: stampede-safe L1 cache with Redis-ready L2 support
        services.AddHybridCache();

        // Fire-and-forget background jobs backed by Hangfire
        services.AddScoped<IBackgroundScheduler, HangfireBackgroundScheduler>();

        return services;
    }
}
