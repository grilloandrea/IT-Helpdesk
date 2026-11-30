namespace Helpdesk.Infrastructure.Storage;

/// <summary>
/// Configuration for the local attachment storage.
/// </summary>
public sealed class AttachmentStorageOptions
{
    public const string SectionName = "Attachments";

    /// <summary>
    /// Directory where uploaded files are written. Relative paths are resolved
    /// against the API content root at startup.
    /// </summary>
    public string StoragePath { get; set; } = "uploads";
}
