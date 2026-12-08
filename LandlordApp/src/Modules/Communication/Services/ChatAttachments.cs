using Lander.src.Infrastructure.FileStorage;

namespace Lander.src.Modules.Communication.Services;

/// <summary>Chat attachments are stored privately and addressed as <c>/api/v1/messages/files/{name}</c>.</summary>
public static class ChatAttachments
{
    public const string UrlPrefix = "/api/v1/messages/files/";

    /// <summary>The stored file name behind a message's FileUrl, or null when it is not one of ours.</summary>
    public static string? StoredName(string? fileUrl)
    {
        if (string.IsNullOrEmpty(fileUrl) || !fileUrl.StartsWith(UrlPrefix, StringComparison.Ordinal)) return null;
        var name = fileUrl[UrlPrefix.Length..];
        return name.Length == 0 || name.Contains('/') || name.Contains('\\') || name.Contains("..") ? null : name;
    }

    /// <summary>Removes the files of deleted messages. One that cannot be removed is only logged.</summary>
    public static async Task DeleteAsync(IFileStorageService files, IEnumerable<string?> fileUrls, ILogger logger)
    {
        foreach (var name in fileUrls.Select(StoredName).OfType<string>().Distinct())
        {
            try
            {
                await files.DeleteIfExistsAsync(FileStorageContainers.ChatFiles, name);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not delete chat file {File}.", name);
            }
        }
    }
}
