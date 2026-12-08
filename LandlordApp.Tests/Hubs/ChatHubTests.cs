using FluentAssertions;
using Lander.src.Infrastructure.Services;
using Lander.src.Modules.Communication.Hubs;
using Lander.src.Modules.Communication.Interfaces;
using Lander.src.Modules.Communication.Dtos.Dto;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace LandlordApp.Tests.Hubs;

public class ChatHubTests
{
    private readonly Mock<IMessageService> _mockMessageService;
    private readonly Mock<IHubCallerClients> _mockClients;
    private readonly Mock<IClientProxy> _mockClientProxy;
    private readonly Mock<IGroupManager> _mockGroups;
    private readonly Mock<HubCallerContext> _mockContext;
    private readonly ChatHub _hub;
    private readonly PresenceTracker _presence = new();
    private readonly Dictionary<object, object?> _items = new();

    public ChatHubTests()
    {
        _mockMessageService = new Mock<IMessageService>();
        _mockClients        = new Mock<IHubCallerClients>();
        _mockClientProxy    = new Mock<IClientProxy>();
        _mockGroups         = new Mock<IGroupManager>();
        _mockContext        = new Mock<HubCallerContext>();

        // By default the caller has a conversation with everyone; the tests about strangers say otherwise.
        _mockMessageService.Setup(s => s.HaveConversationAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(true);

        _mockContext.Setup(c => c.ConnectionId).Returns("conn-1");
        _mockContext.Setup(c => c.Items).Returns(_items);

        // GetCurrentUserId() reads the "userId" claim from Context.User
        var claims = new List<System.Security.Claims.Claim>
        {
            new("userId", "1")
        };
        var identity = new System.Security.Claims.ClaimsIdentity(claims, "Test");
        var principal = new System.Security.Claims.ClaimsPrincipal(identity);
        _mockContext.Setup(c => c.User).Returns(principal);

        _mockClients.Setup(c => c.Group(It.IsAny<string>())).Returns(_mockClientProxy.Object);
        _mockGroups.Setup(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockGroups.Setup(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Real in-memory distributed cache — a loose IDistributedCache mock returns
        // an empty byte[] which the rate limiter would misparse.
        var cache = new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));

        _hub = new ChatHub(_mockMessageService.Object, cache, _presence)
        {
            Clients = _mockClients.Object,
            Groups  = _mockGroups.Object,
            Context = _mockContext.Object
        };
    }

    private static MessageDto MakeMessageDto(int senderId = 1, int receiverId = 2, string text = "Hi")
        => new MessageDto
        {
            MessageId         = 1,
            SenderId          = senderId,
            ReceiverId        = receiverId,
            MessageText       = text,
            SentAt            = DateTime.UtcNow,
            IsRead            = false,
            SenderName        = "Sender One",
            ReceiverName      = "Receiver One"
        };

    // ─── OnConnectedAsync ────────────────────────────────────────────────────

    [Fact]
    public async Task OnConnectedAsync_PutsTheConnectionInTheOwnersRoom_WithoutTheClientAskingToJoin()
    {
        // A message that arrives before the client has joined, or after an automatic reconnect, must not be lost.
        await _hub.OnConnectedAsync();

        _mockGroups.Verify(
            g => g.AddToGroupAsync("conn-1", "user_1", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnConnectedAsync_WithoutAUserClaim_JoinsNothing()
    {
        _mockContext.Setup(c => c.User).Returns(new System.Security.Claims.ClaimsPrincipal());

        await _hub.OnConnectedAsync();

        _mockGroups.Verify(
            g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─── JoinChatRoom ────────────────────────────────────────────────────────

    [Fact]
    public async Task JoinChatRoom_OwnRoom_AddsConnectionToCorrectGroup()
    {
        // Caller's "userId" claim is 1 — joining own room succeeds
        await _hub.JoinChatRoom(1);

        _mockGroups.Verify(
            g => g.AddToGroupAsync("conn-1", "user_1", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task JoinChatRoom_OtherUsersRoom_ThrowsUnauthorized()
    {
        var act = () => _hub.JoinChatRoom(99);

        await act.Should().ThrowAsync<HubException>().WithMessage("Unauthorized");
        _mockGroups.Verify(
            g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─── SendMessage ─────────────────────────────────────────────────────────

    [Fact]
    public async Task SendMessage_SendsThroughTheMessageService()
    {
        var dto = MakeMessageDto(senderId: 1, receiverId: 2, text: "Hello");
        _mockMessageService.Setup(s => s.SendMessageAsync(1, 2, "Hello", false))
            .ReturnsAsync(dto);

        await _hub.SendMessage(2, "Hello");

        _mockMessageService.Verify(s => s.SendMessageAsync(1, 2, "Hello", false), Times.Once);
    }

    [Fact]
    public async Task SendMessage_LeavesTheLiveEventsToTheService_SoNobodyGetsTheMessageTwice()
    {
        // MessageService.SendMessageAsync already pushes "ReceiveMessage" and "MessageSent".
        var dto = MakeMessageDto(senderId: 1, receiverId: 7);
        _mockMessageService.Setup(s => s.SendMessageAsync(1, 7, "Test", false))
            .ReturnsAsync(dto);

        await _hub.SendMessage(7, "Test");

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─── MarkMessageAsRead ───────────────────────────────────────────────────

    [Fact]
    public async Task MarkMessageAsRead_CallsMarkAsReadOnService()
    {
        var dto = MakeMessageDto(senderId: 1, receiverId: 2);
        _mockMessageService.Setup(s => s.IsMessageRecipientAsync(10, 1)).ReturnsAsync(true);
        _mockMessageService.Setup(s => s.MarkAsReadAsync(10)).Returns(Task.CompletedTask);
        _mockMessageService.Setup(s => s.GetMessageByIdAsync(10)).ReturnsAsync(dto);

        await _hub.MarkMessageAsRead(10);

        _mockMessageService.Verify(s => s.MarkAsReadAsync(10), Times.Once);
    }

    [Fact]
    public async Task MarkMessageAsRead_LeavesTheMessageReadEventToTheService_SoItIsNotSentTwice()
    {
        // MessageService.MarkAsReadAsync pushes "MessageRead" to the sender itself because the REST
        // path (opening a conversation) shares it; the hub must not send a second copy.
        var dto = MakeMessageDto(senderId: 5, receiverId: 2);
        _mockMessageService.Setup(s => s.IsMessageRecipientAsync(10, 1)).ReturnsAsync(true);
        _mockMessageService.Setup(s => s.MarkAsReadAsync(10)).Returns(Task.CompletedTask);
        _mockMessageService.Setup(s => s.GetMessageByIdAsync(10)).ReturnsAsync(dto);

        await _hub.MarkMessageAsRead(10);

        _mockMessageService.Verify(s => s.MarkAsReadAsync(10), Times.Once);
        _mockClientProxy.Verify(
            c => c.SendCoreAsync("MessageRead", It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task MarkMessageAsRead_MessageNotFound_DoesNotBroadcast()
    {
        _mockMessageService.Setup(s => s.IsMessageRecipientAsync(999, 1)).ReturnsAsync(true);
        _mockMessageService.Setup(s => s.MarkAsReadAsync(999)).Returns(Task.CompletedTask);
        _mockMessageService.Setup(s => s.GetMessageByIdAsync(999)).ReturnsAsync((MessageDto?)null);

        await _hub.MarkMessageAsRead(999);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync("MessageRead", It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─── UserTyping ──────────────────────────────────────────────────────────

    [Fact]
    public async Task UserTyping_SendsUserTypingEventToReceiverGroup()
    {
        await _hub.UserTyping(3);

        _mockClients.Verify(c => c.Group("user_3"), Times.Once);
        _mockClientProxy.Verify(
            c => c.SendCoreAsync("UserTyping", It.IsAny<object[]>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UserTyping_ToSomeoneTheCallerNeverTalkedTo_SendsNothing()
    {
        _mockMessageService.Setup(s => s.HaveConversationAsync(1, 7)).ReturnsAsync(false);

        await _hub.UserTyping(7);

        _mockClients.Verify(c => c.Group("user_7"), Times.Never);
    }

    [Fact]
    public async Task UserTyping_ToSomeoneWhoBlockedTheCaller_SendsNothing()
    {
        _mockMessageService.Setup(s => s.IsUserBlockedAsync(7, 1)).ReturnsAsync(true);

        await _hub.UserTyping(7);

        _mockClients.Verify(c => c.Group("user_7"), Times.Never);
    }

    [Fact]
    public async Task WatchPresence_OfAStranger_SaysOfflineAndDoesNotSubscribe()
    {
        _mockMessageService.Setup(s => s.HaveConversationAsync(1, 7)).ReturnsAsync(false);
        _presence.Connected(7, "their-tab");

        (await _hub.WatchPresence(7)).Should().BeFalse();

        _mockGroups.Verify(g => g.AddToGroupAsync("conn-1", ChatHub.PresenceGroup(7), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UserTyping_DoesNotSendToSenderGroup()
    {
        await _hub.UserTyping(3);

        // Verify group "user_1" was never requested
        _mockClients.Verify(c => c.Group("user_1"), Times.Never);
    }

    // ─── OnConnectedAsync / OnDisconnectedAsync ───────────────────────────────

    [Fact]
    public async Task OnConnectedAsync_DoesNotThrow()
    {
        var act = async () => await _hub.OnConnectedAsync();
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task OnDisconnectedAsync_DoesNotThrow()
    {
        var act = async () => await _hub.OnDisconnectedAsync(null);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task OnDisconnectedAsync_WithException_DoesNotThrow()
    {
        var act = async () => await _hub.OnDisconnectedAsync(new Exception("connection dropped"));
        await act.Should().NotThrowAsync();
    }

    // ─── WatchPresence ───────────────────────────────────────────────────────

    [Fact]
    public async Task WatchPresence_SaysWhetherTheOtherPersonIsOnline_NotWhetherTheCallerIs()
    {
        // The caller (user 1) is connected; that alone used to make the header say "online".
        _presence.Connected(1, "conn-1");

        (await _hub.WatchPresence(2)).Should().BeFalse();

        _presence.Connected(2, "their-tab");
        (await _hub.WatchPresence(2)).Should().BeTrue();
    }

    [Fact]
    public async Task WatchPresence_SubscribesToTheirChanges()
    {
        await _hub.WatchPresence(2);

        _mockGroups.Verify(g => g.AddToGroupAsync("conn-1", ChatHub.PresenceGroup(2), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WatchPresence_OfAnotherPerson_StopsWatchingThePreviousOne()
    {
        await _hub.WatchPresence(2);
        await _hub.WatchPresence(3);

        _mockGroups.Verify(g => g.RemoveFromGroupAsync("conn-1", ChatHub.PresenceGroup(2), It.IsAny<CancellationToken>()), Times.Once);
        _mockGroups.Verify(g => g.AddToGroupAsync("conn-1", ChatHub.PresenceGroup(3), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WatchPresence_OfSomebodyWhoBlockedTheCaller_NeverShowsThemOnline()
    {
        _presence.Connected(2, "their-tab");
        _mockMessageService.Setup(s => s.IsUserBlockedAsync(2, 1)).ReturnsAsync(true);

        (await _hub.WatchPresence(2)).Should().BeFalse();

        _mockGroups.Verify(g => g.AddToGroupAsync(It.IsAny<string>(), ChatHub.PresenceGroup(2), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnwatchPresence_LeavesTheGroup()
    {
        await _hub.WatchPresence(2);

        await _hub.UnwatchPresence();

        _mockGroups.Verify(g => g.RemoveFromGroupAsync("conn-1", ChatHub.PresenceGroup(2), It.IsAny<CancellationToken>()), Times.Once);
    }
}

public class PresenceBroadcasterTests
{
    [Fact]
    public async Task A_change_of_presence_reaches_the_people_watching_that_user()
    {
        var proxy = new Mock<IClientProxy>();
        var clients = new Mock<IHubClients>();
        clients.Setup(c => c.Group(ChatHub.PresenceGroup(5))).Returns(proxy.Object);
        var hub = new Mock<IHubContext<ChatHub>>();
        hub.Setup(h => h.Clients).Returns(clients.Object);
        var tracker = new PresenceTracker();
        var broadcaster = new PresenceBroadcaster(tracker, hub.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PresenceBroadcaster>.Instance);
        await broadcaster.StartAsync(CancellationToken.None);

        tracker.Connected(5, "tab");

        proxy.Verify(p => p.SendCoreAsync("PresenceChanged",
            It.Is<object?[]>(args => args.Length == 1 && args[0]!.ToString()!.Contains("online = True")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_failed_push_does_not_break_the_connection_that_caused_it()
    {
        var clients = new Mock<IHubClients>();
        clients.Setup(c => c.Group(It.IsAny<string>())).Throws(new InvalidOperationException("backplane down"));
        var hub = new Mock<IHubContext<ChatHub>>();
        hub.Setup(h => h.Clients).Returns(clients.Object);
        var broadcaster = new PresenceBroadcaster(new PresenceTracker(), hub.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PresenceBroadcaster>.Instance);

        var act = () => broadcaster.PushAsync(5, false);

        await act.Should().NotThrowAsync();
    }
}
