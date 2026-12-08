using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Lander;
using Lander.src.Common;
using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Communication.Models;
using Lander.src.Modules.Communication.Services;
using LandlordApp.Tests.E2eTests.Infrastructure;
using LandlordApp.Tests.E2eTests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LandlordApp.Tests.E2eTests.Tests;

/// <summary>
/// The chat background saved on the account, and what happens to messages over time:
///   – PUT /api/v1/auth/chat-background
///   – MessageRetentionService (conversations idle for 12 months go, with their files)
///   – account deletion with a reported message
/// </summary>
[Collection(E2eCollection.Name)]
public class ChatPrivacyE2eTests : E2eTestBase
{
    public ChatPrivacyE2eTests(E2eFixture fixture) : base(fixture) { }

    private static readonly DateTime LongAgo = DateTime.UtcNow.AddMonths(-13);

    // ── Chat background ───────────────────────────────────────────────────────

    [Fact]
    public async Task ChatBackground_Known_IsSavedAndShownOnOwnProfile()
    {
        var user   = await Data.CreateUserAsync("bg-own@e2e.com");
        var client = CreateAuthenticatedClient(user.UserId, user.UserGuid);

        var put = await client.PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = "mint" });
        put.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ReadBackgroundAsync(client, user.UserId)).Should().Be("mint");
    }

    [Fact]
    public async Task ChatBackground_Null_GoesBackToDefault()
    {
        var user   = await Data.CreateUserAsync("bg-reset@e2e.com");
        var client = CreateAuthenticatedClient(user.UserId, user.UserGuid);
        await client.PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = "dots" });

        var put = await client.PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = (string?)null });

        put.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReadBackgroundAsync(client, user.UserId)).Should().BeNull();
    }

    [Fact]
    public async Task ChatBackground_Unknown_Returns400()
    {
        var user   = await Data.CreateUserAsync("bg-bad@e2e.com");
        var client = CreateAuthenticatedClient(user.UserId, user.UserGuid);

        var put = await client.PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = "url(javascript:x)" });

        put.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadBackgroundAsync(client, user.UserId)).Should().BeNull();
    }

    [Fact]
    public async Task ChatBackground_IsNotShownOnSomeoneElsesProfile()
    {
        var owner  = await Data.CreateUserAsync("bg-owner@e2e.com");
        var other  = await Data.CreateUserAsync("bg-viewer@e2e.com");
        await CreateAuthenticatedClient(owner.UserId, owner.UserGuid)
            .PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = "sand" });

        var viewer = CreateAuthenticatedClient(other.UserId, other.UserGuid);

        (await ReadBackgroundAsync(viewer, owner.UserId)).Should().BeNull();
    }

    [Fact]
    public async Task ChatBackground_WithoutAuth_Returns401()
    {
        var put = await HttpClient.PutAsJsonAsync("/api/v1/auth/chat-background", new { Background = "mint" });

        put.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── Message retention ─────────────────────────────────────────────────────

    [Fact]
    public async Task Retention_IdleConversation_IsDeletedWithItsFiles()
    {
        var a = await Data.CreateUserAsync("ret-old-a@e2e.com");
        var b = await Data.CreateUserAsync("ret-old-b@e2e.com");
        var file = await SeedAttachmentAsync("old-photo.jpg");
        await SeedMessageAsync(a.UserId, b.UserId, LongAgo, $"{ChatAttachments.UrlPrefix}{file}");
        await SeedMessageAsync(b.UserId, a.UserId, LongAgo.AddDays(1));

        await RunRetentionAsync();

        (await CountMessagesAsync(a.UserId, b.UserId)).Should().Be(0);
        Fixture.Factory.Storage.PathsIn(FileStorageContainers.ChatFiles).Should().NotContain(file);
    }

    [Fact]
    public async Task Retention_ConversationWithARecentMessage_IsKeptWhole()
    {
        var a = await Data.CreateUserAsync("ret-new-a@e2e.com");
        var b = await Data.CreateUserAsync("ret-new-b@e2e.com");
        var file = await SeedAttachmentAsync("kept-photo.jpg");
        await SeedMessageAsync(a.UserId, b.UserId, LongAgo, $"{ChatAttachments.UrlPrefix}{file}");
        await SeedMessageAsync(b.UserId, a.UserId, DateTime.UtcNow.AddDays(-2));

        await RunRetentionAsync();

        (await CountMessagesAsync(a.UserId, b.UserId)).Should().Be(2);
        Fixture.Factory.Storage.PathsIn(FileStorageContainers.ChatFiles).Should().Contain(file);
    }

    [Fact]
    public async Task Retention_MessageUnderPendingReport_IsKeptUntilResolved()
    {
        var a = await Data.CreateUserAsync("ret-rep-a@e2e.com");
        var b = await Data.CreateUserAsync("ret-rep-b@e2e.com");
        var reported = await SeedMessageAsync(a.UserId, b.UserId, LongAgo);
        await SeedMessageAsync(b.UserId, a.UserId, LongAgo);
        await Data.CreateReportedMessageAsync(reported.MessageId, b.UserId, a.UserId);

        await RunRetentionAsync();

        var ctx = FreshContext();
        (await CountMessagesAsync(a.UserId, b.UserId)).Should().Be(1);
        (await ctx.Messages.AnyAsync(m => m.MessageId == reported.MessageId)).Should().BeTrue();
        (await ctx.ReportedMessages.CountAsync(r => r.MessageId == reported.MessageId)).Should().Be(1);
    }

    [Fact]
    public async Task Retention_MessageWithResolvedReport_GoesWithItsReport()
    {
        var a = await Data.CreateUserAsync("ret-res-a@e2e.com");
        var b = await Data.CreateUserAsync("ret-res-b@e2e.com");
        var reported = await SeedMessageAsync(a.UserId, b.UserId, LongAgo);
        var report   = await Data.CreateReportedMessageAsync(reported.MessageId, b.UserId, a.UserId);
        await FreshContext().ReportedMessages
            .Where(r => r.ReportId == report.ReportId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ApplicationStatuses.Resolved));

        await RunRetentionAsync();

        var ctx = FreshContext();
        (await CountMessagesAsync(a.UserId, b.UserId)).Should().Be(0);
        (await ctx.ReportedMessages.AnyAsync(r => r.ReportId == report.ReportId)).Should().BeFalse();
    }

    [Fact]
    public async Task Retention_IdleGroup_IsDeleted_ActiveGroupStays()
    {
        var a = await Data.CreateUserAsync("ret-grp-a@e2e.com");
        var b = await Data.CreateUserAsync("ret-grp-b@e2e.com");
        var idle   = await SeedGroupAsync(a.UserId, b.UserId, LongAgo);
        var active = await SeedGroupAsync(a.UserId, b.UserId, DateTime.UtcNow.AddDays(-1));

        await RunRetentionAsync();

        var ctx = FreshContext();
        (await ctx.ChatGroups.AnyAsync(g => g.GroupId == idle)).Should().BeFalse();
        (await ctx.ChatGroupMembers.AnyAsync(m => m.GroupId == idle)).Should().BeFalse();
        (await ctx.ChatGroupMessages.AnyAsync(m => m.GroupId == idle)).Should().BeFalse();
        (await ctx.ChatGroups.AnyAsync(g => g.GroupId == active)).Should().BeTrue();
        (await ctx.ChatGroupMessages.CountAsync(m => m.GroupId == active)).Should().Be(1);
    }

    // ── Account deletion ──────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteUser_WithAReportedMessageAndAFile_RemovesThemAll()
    {
        var user  = await Data.CreateUserAsync("del-rep-user@e2e.com");
        var other = await Data.CreateUserAsync("del-rep-other@e2e.com");
        var file  = await SeedAttachmentAsync("del-photo.jpg");
        var msg   = await SeedMessageAsync(user.UserId, other.UserId, DateTime.UtcNow, $"{ChatAttachments.UrlPrefix}{file}");
        await Data.CreateReportedMessageAsync(msg.MessageId, other.UserId, user.UserId);
        var client = CreateAuthenticatedClient(user.UserId, user.UserGuid);

        var response = await new DeleteUserEndpoint(client).CallAsync(user.UserGuid);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var ctx = FreshContext();
        (await CountMessagesAsync(user.UserId, other.UserId)).Should().Be(0);
        (await ctx.ReportedMessages.AnyAsync(r => r.MessageId == msg.MessageId)).Should().BeFalse();
        Fixture.Factory.Storage.PathsIn(FileStorageContainers.ChatFiles).Should().NotContain(file);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static async Task<string?> ReadBackgroundAsync(HttpClient client, int userId)
    {
        var res = await client.GetAsync($"/api/v1/auth/profile/{userId}");
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.TryGetProperty("chatBackground", out var bg) && bg.ValueKind == JsonValueKind.String ? bg.GetString() : null;
    }

    /// <summary>A context of its own, so nothing is answered from what the seeding context still tracks.</summary>
    private CommunicationsContext FreshContext() =>
        Fixture.Factory.Services.CreateScope().ServiceProvider.GetRequiredService<CommunicationsContext>();

    private async Task RunRetentionAsync()
    {
        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MessageRetentionService>().RunAsync();
    }

    private async Task<Message> SeedMessageAsync(int senderId, int receiverId, DateTime sentAt, string? fileUrl = null)
    {
        var ctx = FreshContext();
        var message = new Message
        {
            SenderId    = senderId,
            ReceiverId  = receiverId,
            MessageText = "Zdravo",
            SentAt      = sentAt,
            CreatedDate = sentAt,
            FileUrl     = fileUrl,
        };
        ctx.Messages.Add(message);
        await ctx.SaveChangesAsync();
        return message;
    }

    private async Task<string> SeedAttachmentAsync(string name)
    {
        await Fixture.Factory.Storage.UploadAsync(FileStorageContainers.ChatFiles, name, new MemoryStream([1, 2, 3]), "image/jpeg");
        return name;
    }

    private async Task<int> SeedGroupAsync(int a, int b, DateTime lastMessageAt)
    {
        var ctx = FreshContext();
        var group = new ChatGroup
        {
            CreatedByUserId = a,
            CreatedDate     = lastMessageAt.AddDays(-1),
            Members         = { new ChatGroupMember { UserId = a }, new ChatGroupMember { UserId = b } },
            Messages        = { new ChatGroupMessage { SenderId = a, MessageText = "Zdravo", SentAt = lastMessageAt } },
        };
        ctx.ChatGroups.Add(group);
        await ctx.SaveChangesAsync();
        return group.GroupId;
    }

    private Task<int> CountMessagesAsync(int a, int b) =>
        FreshContext().Messages.CountAsync(m => (m.SenderId == a && m.ReceiverId == b) || (m.SenderId == b && m.ReceiverId == a));
}
