using Lander.src.Common;
using Lander.src.Infrastructure.FileStorage;
using Lander.src.Modules.Communication.Services;
using Microsoft.EntityFrameworkCore;

namespace Lander.src.Modules.Communication.Implementation;

/// <summary>
/// Deletes all messages sent or received by a user when the account is deleted, with their attachments
/// and the reports about them (a report would otherwise keep the message, and the account, from going).
/// </summary>
public class MessageUserDeletedHandler : IUserDeletedHandler
{
    private readonly CommunicationsContext _context;
    private readonly IFileStorageService _files;
    private readonly ILogger<MessageUserDeletedHandler> _logger;

    public MessageUserDeletedHandler(CommunicationsContext context, IFileStorageService files, ILogger<MessageUserDeletedHandler> logger)
    {
        _context = context;
        _files = files;
        _logger = logger;
    }

    public async Task HandleAsync(int userId)
    {
        var messages = await _context.Messages
            .Where(m => m.SenderId == userId || m.ReceiverId == userId)
            .ToListAsync();

        if (messages.Count > 0)
        {
            var ids = messages.Select(m => m.MessageId).ToList();
            _context.ReportedMessages.RemoveRange(await _context.ReportedMessages.Where(r => ids.Contains(r.MessageId)).ToListAsync());
            _context.Messages.RemoveRange(messages);
        }

        // Group conversations: the user's own messages go and they leave every group; the others keep theirs.
        _context.ChatGroupMessages.RemoveRange(await _context.ChatGroupMessages.Where(m => m.SenderId == userId).ToListAsync());
        _context.ChatGroupMembers.RemoveRange(await _context.ChatGroupMembers.Where(m => m.UserId == userId).ToListAsync());

        if (_context.ChangeTracker.HasChanges())
            await _context.SaveEntitiesAsync();

        // Files last: if saving failed, the messages (and their files) are still there to retry.
        await ChatAttachments.DeleteAsync(_files, messages.Select(m => m.FileUrl), _logger);
    }
}
