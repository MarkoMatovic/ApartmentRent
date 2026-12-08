using Lander.src.Modules.Communication.Dtos.Dto;
using Lander.src.Modules.Communication.Dtos.InputDto;
using Microsoft.AspNetCore.Http;
namespace Lander.src.Modules.Communication.Interfaces;
public interface IMessageService
{
    /// <summary>
    /// Returns null when the request is a duplicate (idempotency key already seen).
    /// </summary>
    Task<MessageDto?> SendMessageAsync(int senderId, int receiverId, string messageText, bool isSuperLike = false, string? idempotencyKey = null,
        string? fileUrl = null, string? fileName = null, long? fileSize = null, string? fileType = null);
    Task<ConversationMessagesDto> GetConversationAsync(int userId1, int userId2, int page = 1, int pageSize = 50);
    Task<List<ConversationDto>> GetUserConversationsAsync(int userId);
    Task MarkAsReadAsync(int messageId);
    /// <summary>
    /// Marks everything <paramref name="otherUserId"/> sent to <paramref name="userId"/> as read, in one
    /// update and with one live "MessagesRead" push to the sender. Returns how many messages changed.
    /// </summary>
    Task<int> MarkConversationAsReadAsync(int userId, int otherUserId);
    Task<bool> IsMessageRecipientAsync(int messageId, int userId);
    /// <summary>Whether the two have exchanged at least one message.</summary>
    Task<bool> HaveConversationAsync(int userId, int otherUserId);
    Task<int> GetUnreadCountAsync(int userId);
    Task<MessageDto?> GetMessageByIdAsync(int messageId);
    
    // Conversation settings
    Task ArchiveConversationAsync(int userId, int otherUserId);
    Task UnarchiveConversationAsync(int userId, int otherUserId);
    Task MuteConversationAsync(int userId, int otherUserId);
    Task UnmuteConversationAsync(int userId, int otherUserId);
    Task BlockUserAsync(int userId, int blockedUserId);
    Task UnblockUserAsync(int userId, int blockedUserId);
    Task<bool> IsUserBlockedAsync(int userId, int otherUserId);
    
    // Conversation management
    Task DeleteConversationAsync(int userId, int otherUserId);
    
    // File upload / download
    Task<string> UploadFileAsync(IFormFile file, int userId);
    Task<bool> IsFileAccessibleAsync(string filename, int userId);
    Task<Stream?> OpenChatFileAsync(string filename, int userId);
    
    // Search
    Task<List<MessageDto>> SearchMessagesAsync(int userId, string query);
    
    // Report abuse
    Task ReportAbuseAsync(int reportedByUserId, ReportMessageDto reportDto);
}
