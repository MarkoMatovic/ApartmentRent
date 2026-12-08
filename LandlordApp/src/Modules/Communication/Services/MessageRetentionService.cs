using Lander.src.Common;
using Lander.src.Infrastructure.FileStorage;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Communication.Services;

/// <summary>
/// Hangfire recurring job (daily 03:30 UTC): deletes conversations nobody has written in for
/// <c>Messages:RetentionMonths</c> months (default 12), together with their attachments. This is the period
/// stated in the privacy policy (ZZPL: data is kept only as long as it is needed).
///
///   • One-to-one: a conversation is the pair of people; it goes as a whole once its newest message is
///     older than the limit. A message under a report that is still being looked at stays until the report
///     is resolved; reports already resolved go with their message.
///   • Group conversations: a group whose newest message (or, with none, its creation) is older than the
///     limit goes with its members and messages.
/// Deleting an account removes that person's messages at once (<see cref="Implementation.MessageUserDeletedHandler"/>).
/// </summary>
public sealed class MessageRetentionService
{
    private const int Batch = 200;

    private readonly CommunicationsContext _context;
    private readonly IFileStorageService _files;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _time;
    private readonly ILogger<MessageRetentionService> _logger;

    public MessageRetentionService(
        CommunicationsContext context,
        IFileStorageService files,
        IConfiguration configuration,
        TimeProvider time,
        ILogger<MessageRetentionService> logger)
    {
        _context = context;
        _files = files;
        _configuration = configuration;
        _time = time;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var months = Math.Max(1, _configuration.GetValue("Messages:RetentionMonths", 12));
        var cutoff = _time.GetUtcNow().UtcDateTime.AddMonths(-months);

        var direct = await DeleteDirectConversationsAsync(cutoff);
        var groups = await DeleteGroupsAsync(cutoff);

        _logger.LogInformation(
            "MessageRetention: removed {Messages} message(s) and {Groups} group conversation(s) older than {Months} months.",
            direct, groups, months);
    }

    private async Task<int> DeleteDirectConversationsAsync(DateTime cutoff)
    {
        // Each conversation once, as (smaller id, larger id), with the time of its newest message.
        var stale = await _context.Messages
            .Where(m => m.SenderId != null && m.ReceiverId != null)
            .GroupBy(m => new
            {
                A = m.SenderId < m.ReceiverId ? m.SenderId : m.ReceiverId,
                B = m.SenderId < m.ReceiverId ? m.ReceiverId : m.SenderId,
            })
            .Where(g => g.Max(m => m.SentAt ?? m.CreatedDate) < cutoff)
            .Select(g => new { g.Key.A, g.Key.B })
            .ToListAsync();

        var deleted = 0;
        foreach (var pair in stale)
        {
            var a = pair.A!.Value;
            var b = pair.B!.Value;
            var messages = await _context.Messages
                .Where(m => (m.SenderId == a && m.ReceiverId == b) || (m.SenderId == b && m.ReceiverId == a))
                .Where(m => !_context.ReportedMessages.Any(r => r.MessageId == m.MessageId && r.Status == ApplicationStatuses.Pending))
                .Select(m => new { m.MessageId, m.FileUrl })
                .ToListAsync();
            if (messages.Count == 0) continue;

            foreach (var chunk in messages.Chunk(Batch))
            {
                var ids = chunk.Select(m => m.MessageId).ToList();
                await _context.ReportedMessages.Where(r => ids.Contains(r.MessageId)).ExecuteDeleteAsync();
                deleted += await _context.Messages.Where(m => ids.Contains(m.MessageId)).ExecuteDeleteAsync();
            }
            await DeleteAttachmentsAsync(messages.Select(m => m.FileUrl));
        }
        return deleted;
    }

    private async Task<int> DeleteGroupsAsync(DateTime cutoff)
    {
        var staleGroupIds = await _context.ChatGroups
            .Where(g => (g.Messages.Max(m => (DateTime?)m.SentAt) ?? g.CreatedDate) < cutoff)
            .Select(g => g.GroupId)
            .ToListAsync();

        foreach (var chunk in staleGroupIds.Chunk(Batch))
        {
            var ids = chunk.ToList();
            await _context.ChatGroupMessages.Where(m => ids.Contains(m.GroupId)).ExecuteDeleteAsync();
            await _context.ChatGroupMembers.Where(m => ids.Contains(m.GroupId)).ExecuteDeleteAsync();
            await _context.ChatGroups.Where(g => ids.Contains(g.GroupId)).ExecuteDeleteAsync();
        }
        return staleGroupIds.Count;
    }

    private Task DeleteAttachmentsAsync(IEnumerable<string?> fileUrls) => ChatAttachments.DeleteAsync(_files, fileUrls, _logger);
}
