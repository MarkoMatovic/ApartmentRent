using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Lander;
using Lander.src.Modules.Payments.Paddle;
using LandlordApp.Tests.E2eTests.Infrastructure;
using LandlordApp.Tests.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LandlordApp.Tests.E2eTests.Tests;

/// <summary>
/// The whole purchase as it happens in production, through HTTP and a real SQL Server: the buyer asks for a
/// checkout (create-payment), Paddle calls the webhook signed with the notification secret, the purchase is
/// granted once however often Paddle repeats itself, shows in the order history, and a full refund takes it
/// back. Only Paddle itself is replaced: a fake client stands in for its API, and the webhooks are signed
/// here exactly as Paddle signs them (ts=…;h1=HMAC-SHA256("{ts}:{body}")).
/// </summary>
[Collection(E2eCollection.Name)]
public class PaymentJourneyE2eTests : E2eTestBase
{
    private const string WebhookSecret = "pdl_ntfset_e2e_journey_secret";

    private sealed class FakePaddle : IPaddleClient
    {
        public List<(string PriceId, Dictionary<string, string> CustomData)> Created { get; } = [];

        public Task<string> CreateTransactionAsync(string priceId, IReadOnlyDictionary<string, string> customData, CancellationToken ct = default)
        {
            lock (Created) Created.Add((priceId, new Dictionary<string, string>(customData)));
            return Task.FromResult($"txn_e2e_{Guid.NewGuid():N}");
        }
    }

    private readonly FakePaddle _paddle = new();
    private readonly WebApplicationFactory<Program> _app;

    public PaymentJourneyE2eTests(E2eFixture fixture) : base(fixture)
    {
        // The shared test host runs without Paddle (checkout answers 503 there); this one has it configured.
        _app = Fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Paddle:Environment"] = "sandbox",
                ["Paddle:ApiKey"] = "pdl_sdbx_apikey_e2e_not_real",
                ["Paddle:ClientToken"] = "test_e2e_not_real",
                ["Paddle:WebhookSecret"] = WebhookSecret,
                ["Paddle:MaxWebhookAgeSeconds"] = "300",
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPaddleClient>();
                services.AddSingleton<IPaddleClient>(_paddle);
            });
        });
    }

    public override async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await base.DisposeAsync();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private HttpClient Client(int userId, Guid userGuid)
    {
        var client = _app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtGenerator.Generate(userId, userGuid));
        return client;
    }

    private string PriceOf(string planId)
    {
        using var scope = _app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOptions<PaddleOptions>>().Value.PriceIds[planId];
    }

    /// <summary>Asks for a checkout like the pricing page does; returns what our API sent to Paddle.</summary>
    private async Task<(string TransactionId, string PriceId, Dictionary<string, string> CustomData)> CheckoutAsync(
        HttpClient buyer, string planId, int? apartmentId = null)
    {
        var response = await buyer.PostAsJsonAsync("/api/payments/create-payment", new { planId, apartmentId });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var transactionId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("transactionId").GetString()!;
        var sent = _paddle.Created.Last();
        return (transactionId, sent.PriceId, sent.CustomData);
    }

    private static string Sign(string body, string secret, long? timestamp = null)
    {
        var ts = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{ts}:{body}"));
        return $"ts={ts};h1={Convert.ToHexStringLower(hash)}";
    }

    /// <summary>Posts a webhook the way Paddle does: the raw JSON and its signature header.</summary>
    private async Task<HttpResponseMessage> WebhookAsync(object payload, string? signature = null, string secret = WebhookSecret)
    {
        var body = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/paddle/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Paddle-Signature", signature ?? Sign(body, secret));
        return await _app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") })
            .SendAsync(request);
    }

    private static object Transaction(string eventType, string transactionId, string priceId, IReadOnlyDictionary<string, string> customData) => new
    {
        event_id = $"evt_{Guid.NewGuid():N}",
        event_type = eventType,
        occurred_at = DateTime.UtcNow.ToString("O"),
        data = new
        {
            id = transactionId,
            status = eventType == "transaction.completed" ? "completed" : "paid",
            custom_data = customData,
            items = new[] { new { price = new { id = priceId }, quantity = 1 } },
        },
    };

    private static object Adjustment(string transactionId, string action = "refund", string status = "approved", string type = "full") => new
    {
        event_id = $"evt_{Guid.NewGuid():N}",
        event_type = "adjustment.updated",
        occurred_at = DateTime.UtcNow.ToString("O"),
        data = new { id = $"adj_{Guid.NewGuid():N}", action, status, type, transaction_id = transactionId },
    };

    private async Task<T> UserValueAsync<T>(int userId, Func<Lander.src.Modules.Users.Domain.Aggregates.RolesAggregate.User, T> pick)
    {
        using var scope = _app.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UsersContext>().Users.AsNoTracking().SingleAsync(u => u.UserId == userId);
        return pick(user);
    }

    // ── the journeys ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Tokens_CheckoutWebhookHistoryAndRefund_EndToEnd()
    {
        var user = await Data.CreateUserAsync("pay-tokens@test.com");
        var buyer = Client(user.UserId, user.UserGuid);
        var before = await UserValueAsync(user.UserId, u => u.TokenBalance);

        // 1. Checkout: our API asks Paddle for a transaction for the right price, with who bought what.
        var (txn, priceId, customData) = await CheckoutAsync(buyer, "tokens-50");
        priceId.Should().Be(PriceOf("tokens-50"));
        customData.Should().Contain(new KeyValuePair<string, string>("userId", user.UserId.ToString()))
            .And.Contain(new KeyValuePair<string, string>("planId", "tokens-50"));

        // 2. Paddle reports the payment: paid first, then completed, then a retry of paid.
        (await WebhookAsync(Transaction("transaction.paid", txn, priceId, customData))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await WebhookAsync(Transaction("transaction.completed", txn, priceId, customData))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await WebhookAsync(Transaction("transaction.paid", txn, priceId, customData))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UserValueAsync(user.UserId, u => u.TokenBalance)).Should().Be(before + 50, "granted once, however often Paddle reports it");

        // 3. The purchase is in the buyer's history.
        var orders = await buyer.GetFromJsonAsync<JsonElement>("/api/payments/my-orders");
        orders.EnumerateArray().Select(o => o.GetProperty("orderNumber").GetString()).Should().Contain(txn);

        // 4. A pending refund changes nothing; the approved full refund takes the tokens back, once.
        (await WebhookAsync(Adjustment(txn, status: "pending_approval"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UserValueAsync(user.UserId, u => u.TokenBalance)).Should().Be(before + 50);
        (await WebhookAsync(Adjustment(txn))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await WebhookAsync(Adjustment(txn))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UserValueAsync(user.UserId, u => u.TokenBalance)).Should().Be(before);
    }

    [Fact]
    public async Task EveryOtherPlan_IsGrantedWhatItSells()
    {
        var user = await Data.CreateUserAsync("pay-plans@test.com");
        var buyer = Client(user.UserId, user.UserGuid);
        var apartment = await Data.CreateApartmentAsync(user.UserId, "Moj stan za isticanje");
        await Data.CreateRoommateAsync(user.UserId);

        async Task BuyAsync(string planId, int? apartmentId = null)
        {
            var (txn, priceId, customData) = await CheckoutAsync(buyer, planId, apartmentId);
            (await WebhookAsync(Transaction("transaction.paid", txn, priceId, customData))).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await BuyAsync("analytics-monthly");
        (await UserValueAsync(user.UserId, u => u.HasPersonalAnalytics)).Should().BeTrue();
        (await UserValueAsync(user.UserId, u => u.AnalyticsUntil)).Should().BeCloseTo(DateTime.UtcNow.AddDays(30), TimeSpan.FromMinutes(5));

        // A year bought on top of the month adds up.
        var (analyticsTxn, analyticsPrice, analyticsData) = await CheckoutAsync(buyer, "analytics-yearly");
        (await WebhookAsync(Transaction("transaction.paid", analyticsTxn, analyticsPrice, analyticsData))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UserValueAsync(user.UserId, u => u.AnalyticsUntil)).Should().BeCloseTo(DateTime.UtcNow.AddDays(395), TimeSpan.FromMinutes(5), "a year on top of the month");

        await BuyAsync("listing-3");
        (await UserValueAsync(user.UserId, u => u.ListingCredits)).Should().Be(3);

        await BuyAsync("priority-30");
        (await UserValueAsync(user.UserId, u => u.PriorityInboxUntil)).Should().BeCloseTo(DateTime.UtcNow.AddDays(30), TimeSpan.FromMinutes(5));

        await BuyAsync("featured-7", apartment.ApartmentId);
        using (var scope = _app.Services.CreateScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<ListingsContext>().Apartments
                .IgnoreQueryFilters().AsNoTracking().SingleAsync(a => a.ApartmentId == apartment.ApartmentId);
            stored.IsFeatured.Should().BeTrue();
            stored.FeaturedUntil.Should().BeCloseTo(DateTime.UtcNow.AddDays(7), TimeSpan.FromMinutes(5));
        }

        await BuyAsync("boost-7");
        using (var scope = _app.Services.CreateScope())
        {
            var roommate = await scope.ServiceProvider.GetRequiredService<RoommatesContext>().Roommates
                .AsNoTracking().SingleAsync(r => r.UserId == user.UserId);
            roommate.BoostedUntil.Should().BeCloseTo(DateTime.UtcNow.AddDays(7), TimeSpan.FromMinutes(5));
        }
    }

    [Fact]
    public async Task EveryPlanOnThePricingPage_CanBeCheckedOut()
    {
        var user = await Data.CreateUserAsync("pay-catalog@test.com");
        var buyer = Client(user.UserId, user.UserGuid);
        var apartment = await Data.CreateApartmentAsync(user.UserId, "Stan");

        // What the pricing page sells (the test host also lists two made-up plans of its own).
        string[] products =
        [
            "analytics-monthly", "analytics-yearly", "tokens-10", "tokens-50", "tokens-150", "featured-7",
            "featured-30", "listing-1", "listing-3", "listing-5", "boost-7", "priority-30",
        ];
        var plans = await buyer.GetFromJsonAsync<JsonElement>("/api/payments/plans");
        plans.EnumerateArray().Select(p => p.GetProperty("planId").GetString()!).Should().Contain(products);

        foreach (var planId in products)
        {
            var (_, priceId, _) = await CheckoutAsync(buyer, planId, planId.StartsWith("featured") ? apartment.ApartmentId : null);
            priceId.Should().Be(PriceOf(planId), $"{planId} must be sold at its own Paddle price");
        }
    }

    [Fact]
    public async Task Webhooks_ThatPaddleDidNotSign_OrThatAreOld_AreRefused_AndGrantNothing()
    {
        var user = await Data.CreateUserAsync("pay-forged@test.com");
        var buyer = Client(user.UserId, user.UserGuid);
        var before = await UserValueAsync(user.UserId, u => u.TokenBalance);
        var (txn, priceId, customData) = await CheckoutAsync(buyer, "tokens-150");
        var paid = Transaction("transaction.paid", txn, priceId, customData);
        var body = JsonSerializer.Serialize(paid);

        (await WebhookAsync(paid, secret: "someone-elses-secret")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await WebhookAsync(paid, signature: "")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var hourOld = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds();
        (await WebhookAsync(paid, signature: Sign(body, WebhookSecret, hourOld))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await UserValueAsync(user.UserId, u => u.TokenBalance)).Should().Be(before);
    }

    [Fact]
    public async Task Analytics_IsSwitchedOnWhenPaid_AndOffAgainByAFullRefundOrByCancelling()
    {
        async Task<(bool On, string Role, DateTime? Until)> StateAsync(int userId)
        {
            using var scope = _app.Services.CreateScope();
            var u = await scope.ServiceProvider.GetRequiredService<UsersContext>().Users.AsNoTracking()
                .Include(x => x.UserRole).SingleAsync(x => x.UserId == userId);
            return (u.HasPersonalAnalytics, u.UserRole!.RoleName, u.AnalyticsUntil);
        }

        // Refunded in full: the analytics, the premium role and the paid time are taken back.
        var refunded = await Data.CreateUserAsync("pay-analytics-refund@test.com");
        var (txn, priceId, customData) = await CheckoutAsync(Client(refunded.UserId, refunded.UserGuid), "analytics-monthly");
        await WebhookAsync(Transaction("transaction.paid", txn, priceId, customData));
        (await StateAsync(refunded.UserId)).Should().Be((true, "Premium Tenant", (await StateAsync(refunded.UserId)).Until));
        (await WebhookAsync(Adjustment(txn))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StateAsync(refunded.UserId)).Should().Be((false, "Tenant", (DateTime?)null));

        // Cancelled by the user: the same switch-off.
        var cancelling = await Data.CreateUserAsync("pay-analytics-cancel@test.com");
        var client = Client(cancelling.UserId, cancelling.UserGuid);
        (txn, priceId, customData) = await CheckoutAsync(client, "analytics-monthly");
        await WebhookAsync(Transaction("transaction.paid", txn, priceId, customData));
        (await StateAsync(cancelling.UserId)).On.Should().BeTrue();
        (await client.PostAsync("/api/payments/cancel-analytics", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StateAsync(cancelling.UserId)).Should().Be((false, "Tenant", (DateTime?)null));
    }

    [Fact]
    public async Task WhatWasPaidFor_DecidesTheGrant_NotWhatTheCustomDataClaims()
    {
        var user = await Data.CreateUserAsync("pay-tamper@test.com");
        var buyer = Client(user.UserId, user.UserGuid);
        var before = await UserValueAsync(user.UserId, u => u.TokenBalance);
        var (txn, priceId, customData) = await CheckoutAsync(buyer, "tokens-10");

        // The cheapest price was paid, but the custom data claims the biggest pack.
        var claimed = new Dictionary<string, string>(customData) { ["planId"] = "tokens-150" };
        (await WebhookAsync(Transaction("transaction.paid", txn, priceId, claimed))).StatusCode.Should().Be(HttpStatusCode.OK);

        (await UserValueAsync(user.UserId, u => u.TokenBalance)).Should().Be(before + 10);
    }

    [Fact]
    public async Task Checkout_RefusesWhatCannotBeSold()
    {
        var user = await Data.CreateUserAsync("pay-refuse@test.com");
        var buyer = Client(user.UserId, user.UserGuid);

        (await buyer.PostAsJsonAsync("/api/payments/create-payment", new { planId = "tokens-999" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await buyer.PostAsJsonAsync("/api/payments/create-payment", new { planId = "featured-7" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "featuring needs the apartment");
        (await _app.CreateClient().PostAsJsonAsync("/api/payments/create-payment", new { planId = "tokens-10" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
