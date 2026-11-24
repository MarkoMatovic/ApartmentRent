using Lander.src.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR;

namespace Lander.src.Modules.Communication.Hubs;

/// <summary>
/// Tells the people who have a conversation with a user open (see <see cref="ChatHub.WatchPresence"/>)
/// when that user comes online or goes offline, so the chat header shows the other person's status
/// live instead of our own connection's.
/// </summary>
public sealed class PresenceBroadcaster : IHostedService
{
    private readonly IPresenceTracker _presence;
    private readonly IHubContext<ChatHub> _hub;
    private readonly ILogger<PresenceBroadcaster> _logger;

    public PresenceBroadcaster(IPresenceTracker presence, IHubContext<ChatHub> hub, ILogger<PresenceBroadcaster> logger)
    {
        _presence = presence;
        _hub = hub;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _presence.PresenceChanged += OnPresenceChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _presence.PresenceChanged -= OnPresenceChanged;
        return Task.CompletedTask;
    }

    // Raised from inside a hub's connect/disconnect: the push must not hold that up or fail it.
    private void OnPresenceChanged(int userId, bool online) => _ = PushAsync(userId, online);

    public async Task PushAsync(int userId, bool online)
    {
        try
        {
            await _hub.Clients.Group(ChatHub.PresenceGroup(userId))
                .SendAsync("PresenceChanged", new { userId, online });
        }
        catch (Exception ex)
        {
            // Purely cosmetic: the next time the conversation is opened the status is asked again.
            _logger.LogWarning(ex, "Could not push the presence of user {UserId}", userId);
        }
    }
}
