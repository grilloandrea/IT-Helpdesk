namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Abstraction over the binary attachment storage. The default implementation
/// writes files to a local directory; the interface allows replacing it with
/// object storage without touching the application layer.
/// </summary>
public interface IAttachmentStorage
{
    /// <summary>
    /// Stores the content under a server-generated random key and returns that key.
    /// </summary>
    Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a readable stream for the stored key. The caller owns the stream.
    /// </summary>
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a stored file. Used to clean up when metadata persistence fails.
    /// </summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}
