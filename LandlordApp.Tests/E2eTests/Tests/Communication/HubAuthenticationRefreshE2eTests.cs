using FluentAssertions;
using LandlordApp.Tests.E2eTests.Infrastructure;
using LandlordApp.Tests.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace LandlordApp.Tests.E2eTests.Tests.Communication;

/// <summary>
/// The chat and notification hub renews the sign-in over the open connection (.NET 11), so chat does not
/// reconnect when the access token runs out, and a renewed token may never switch the connection to
/// somebody else.
/// </summary>
[Collection(E2eCollection.Name)]
public class HubAuthenticationRefreshE2eTests : E2eTestBase
{
    public HubAuthenticationRefreshE2eTests(E2eFixture fixture) : base(fixture) { }

    private sealed class Signal
    {
        public int Refreshed;
        public int Failed;
    }

    private HubConnection Connect(Func<string> token, Signal signal)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl("https://localhost/chatHub", options =>
            {
                options.HttpMessageHandlerFactory = _ => Fixture.Factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token());
            })
            .WithAuthenticationRefresh(options => options.EnableAutoRefresh = false)
            .Build();
        connection.AuthenticationRefreshed += _ => { Interlocked.Increment(ref signal.Refreshed); return Task.CompletedTask; };
        connection.AuthenticationRefreshFailed += _ => { Interlocked.Increment(ref signal.Failed); return Task.CompletedTask; };
        return connection;
    }

    private static async Task RefreshAsync(HubConnection connection)
    {
        try { await connection.RefreshAuthenticationAsync(); }
        catch { /* a refused refresh is reported through AuthenticationRefreshFailed */ }
    }

    [Fact]
    public async Task RenewedTokenOfTheSameUser_KeepsTheConnectionOpen()
    {
        var ana = await Data.CreateUserAsync("hub-refresh-ana@test.com");
        var signal = new Signal();
        await using var connection = Connect(() => TestJwtGenerator.Generate(ana.UserId, ana.UserGuid), signal);
        await connection.StartAsync();

        await RefreshAsync(connection);

        signal.Refreshed.Should().Be(1);
        signal.Failed.Should().Be(0);
        connection.State.Should().Be(HubConnectionState.Connected);
    }

    [Fact]
    public async Task TokenOfSomebodyElse_IsRefused()
    {
        var ana = await Data.CreateUserAsync("hub-refresh-ana2@test.com");
        var marko = await Data.CreateUserAsync("hub-refresh-marko@test.com");
        var current = TestJwtGenerator.Generate(ana.UserId, ana.UserGuid);
        var signal = new Signal();
        await using var connection = Connect(() => current, signal);
        await connection.StartAsync();

        current = TestJwtGenerator.Generate(marko.UserId, marko.UserGuid);
        await RefreshAsync(connection);

        signal.Refreshed.Should().Be(0);
        signal.Failed.Should().Be(1);
    }
}
