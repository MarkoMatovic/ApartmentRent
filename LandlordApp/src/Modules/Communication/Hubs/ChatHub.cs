using Lander.src.Infrastructure.Services;
using Lander.src.Modules.Communication.Dtos.Dto;
using Lander.src.Modules.Communication.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Distributed;
using System.Security.Claims;

namespace Lander.src.Modules.Communication.Hubs;

/// <summary>
/// The one live connection of a browser tab: chat, and the notifications of the bell (which had their own
/// hub, so every tab held two connections). Also mapped at /notificationHub for tabs opened before that.
/// </summary>
[Authorize]
public class ChatHub : Hub
{
    private readonly IMessageService _messageService;
    private readonly IDistributedCache _cache;
    private readonly IPresenceTracker _presence;

    private const int MessageRateLimitPerMinute = 30;
    private const int MaxMessageLength = 4000;
    private const string WatchedUserKey = "presence:watched";

    public ChatHub(IMessageService messageService, IDistributedCache cache, IPresenceTracker presence)
    {
        _messageService = messageService;
        _cache = cache;
        _presence = presence;
    }

    /// <summary>The group the bell's notifications are sent to (the user id).</summary>
    public static string NotificationGroup(int userId) => userId.ToString();

    /// <summary>The connections that have a conversation with this user open and show their status.</summary>
    public static string PresenceGroup(int userId) => $"presence_{userId}";

    /// <summary>
    /// The chat opened a conversation with <paramref name="otherUserId"/>: returns whether that person is
    /// online and, from now on, pushes "PresenceChanged" to this connection when it changes. One person is
    /// watched per connection; opening another conversation stops watching the previous one. Somebody who
    /// blocked the caller is never shown as online, and neither is somebody the caller has never exchanged
    /// a message with: otherwise anyone could follow when any user is online.
    /// </summary>
    public async Task<bool> WatchPresence(int otherUserId)
    {
        var callerId = GetCurrentUserId();

        if (Context.Items.TryGetValue(WatchedUserKey, out var previous) && previous is int previousId)
        {
            if (previousId == otherUserId) return _presence.IsOnline(otherUserId);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, PresenceGroup(previousId));
            Context.Items.Remove(WatchedUserKey);
        }

        if (otherUserId == callerId
            || await _messageService.IsUserBlockedAsync(otherUserId, callerId)
            || !await _messageService.HaveConversationAsync(callerId, otherUserId))
            return false;

        await Groups.AddToGroupAsync(Context.ConnectionId, PresenceGroup(otherUserId));
        Context.Items[WatchedUserKey] = otherUserId;
        return _presence.IsOnline(otherUserId);
    }

    /// <summary>The chat closed the conversation (or the page): stop pushing that person's status.</summary>
    public async Task UnwatchPresence()
    {
        if (Context.Items.TryGetValue(WatchedUserKey, out var previous) && previous is int previousId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, PresenceGroup(previousId));
            Context.Items.Remove(WatchedUserKey);
        }
    }

    /// <summary>
    /// Puts every new connection into its owner's chat room and notification group right away (the user id
    /// comes from the token), so nothing that arrives before the client has asked to join, or after an
    /// automatic reconnect, is lost.
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        if (int.TryParse(Context.User?.FindFirstValue("userId"), out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
            await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroup(userId));
        }

        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Joins the caller to their own notification group (tabs opened before the hubs were merged still ask).
    /// The user id is taken from the token; asking for somebody else's group closes the connection.
    /// </summary>
    public async Task JoinNotificationGroup(int userId)
    {
        if (!int.TryParse(Context.User?.FindFirstValue("userId"), out var callerId) || callerId != userId)
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroup(callerId));
    }

    /// <summary>Admin-only broadcast to everybody on the site.</summary>
    [Authorize(Roles = "Admin")]
    public async Task SendNotificationToAll(string message)
    {
        await Clients.All.SendAsync("ReceiveNotification", message);
    }

    private int GetCurrentUserId()
    {
        var claim = Context.User?.FindFirstValue("userId");
        if (string.IsNullOrEmpty(claim) || !int.TryParse(claim, out var id))
            throw new HubException("Unauthorized");
        return id;
    }

    // Uses IDistributedCache (Redis in prod, in-memory in dev) so the rate limit
    // is shared across all horizontally scaled instances.
    private async Task EnforceMessageRateLimitAsync(int userId)
    {
        var minute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var key = $"chat:rl:{userId}:{minute}";

        var raw = await _cache.GetStringAsync(key);
        // TryParse — a missing or corrupted cache entry must never break messaging
        var count = int.TryParse(raw, out var parsed) ? parsed : 0;

        if (count >= MessageRateLimitPerMinute)
            throw new HubException("Previše poruka — pričekajte trenutak.");

        await _cache.SetStringAsync(key, (count + 1).ToString(),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2) });
    }

    public async Task JoinChatRoom(int userId)
    {
        var callerId = GetCurrentUserId();
        if (callerId != userId) throw new HubException("Unauthorized");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
    }

    public async Task SendMessage(int receiverId, string messageText)
    {
        if (string.IsNullOrWhiteSpace(messageText))
            throw new HubException("Poruka ne može biti prazna.");
        if (messageText.Length > MaxMessageLength)
            throw new HubException($"Poruka ne smije biti duža od {MaxMessageLength} znakova.");

        var senderId = GetCurrentUserId();
        await EnforceMessageRateLimitAsync(senderId);

        // SendMessageAsync pushes "ReceiveMessage" and "MessageSent" itself (it is shared with the REST
        // path), so the hub sends nothing more: a second copy reached every client twice.
        try
        {
            await _messageService.SendMessageAsync(senderId, receiverId, messageText);
        }
        catch (InvalidOperationException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    public async Task MarkMessageAsRead(int messageId)
    {
        var callerId = GetCurrentUserId();

        if (!await _messageService.IsMessageRecipientAsync(messageId, callerId))
            throw new HubException("Unauthorized");

        // MarkAsReadAsync pushes "MessageRead" to the sender itself (it is shared with the REST path).
        await _messageService.MarkAsReadAsync(messageId);
    }

    /// <summary>
    /// "Typing..." goes only to someone the caller already talks to and who has not blocked them;
    /// before, anyone could send it to any user id. A "yes" is remembered per connection, so a typing
    /// burst costs one query; a "no" is asked again (the first message may be on its way).
    /// </summary>
    public async Task UserTyping(int receiverId)
    {
        var userId = GetCurrentUserId();
        var key = $"typing:{receiverId}";
        if (!Context.Items.ContainsKey(key))
        {
            var allowed = receiverId != userId
                && await _messageService.HaveConversationAsync(userId, receiverId)
                && !await _messageService.IsUserBlockedAsync(receiverId, userId);
            if (!allowed) return;
            Context.Items[key] = true;
        }
        await Clients.Group($"user_{receiverId}").SendAsync("UserTyping", new { userId });
    }
}
