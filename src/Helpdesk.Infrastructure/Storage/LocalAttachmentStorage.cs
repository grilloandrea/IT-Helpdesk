using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Microsoft.Extensions.Options;

namespace Helpdesk.Infrastructure.Storage;

/// <summary>
/// Stores attachments in a local directory using server-generated random file
/// names. Every path is validated so that reads and writes stay inside the
/// configured root directory.
/// </summary>
public sealed class LocalAttachmentStorage(IOptions<AttachmentStorageOptions> options) : IAttachmentStorage
{
    private readonly string _rootPath = ResolveRootPath(options.Value.StoragePath);

    public async Task<string> SaveAsync(Stream content, string fileExtension, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var extension = NormalizeExtension(fileExtension);
        var storageKey = $"{Guid.NewGuid():N}{extension}";
        var finalPath = ResolvePath(storageKey);
        var temporaryPath = $"{finalPath}.tmp";

        Directory.CreateDirectory(_rootPath);

        try
        {
            await using (var target = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                FileOptions.Asynchronous))
            {
                await content.CopyToAsync(target, cancellationToken);
            }

            File.Move(temporaryPath, finalPath);
            return storageKey;
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var path = ResolvePath(storageKey);

        if (!File.Exists(path))
        {
            throw new NotFoundException("Allegato non trovato.");
        }

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous);

        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            TryDelete(ResolvePath(storageKey));
        }
        catch (ForbiddenAccessException)
        {
            // The key did not come from this storage; there is nothing to delete.
        }

        return Task.CompletedTask;
    }

    private static string ResolveRootPath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
        {
            throw new InvalidOperationException("La directory degli allegati non è configurata.");
        }

        return Path.GetFullPath(storagePath);
    }

    private string ResolvePath(string storageKey)
    {
        if (!TicketAttachment.IsSafeStorageKey(storageKey))
        {
            throw new ForbiddenAccessException("Il percorso dell'allegato non è valido.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storageKey));
        var relativePath = Path.GetRelativePath(_rootPath, fullPath);

        if (Path.IsPathRooted(relativePath)
            || relativePath.StartsWith("..", StringComparison.Ordinal)
            || relativePath.Equals("..", StringComparison.Ordinal))
        {
            throw new ForbiddenAccessException("Il percorso dell'allegato non è valido.");
        }

        return fullPath;
    }

    private static string NormalizeExtension(string fileExtension)
    {
        if (string.IsNullOrWhiteSpace(fileExtension))
        {
            throw new ArgumentException("L'estensione del file è obbligatoria.", nameof(fileExtension));
        }

        var extension = fileExtension.Trim().ToLowerInvariant();

        if (extension.Length is < 2 or > 10
            || !extension.StartsWith('.')
            || extension.IndexOfAny(['/', '\\', '\0']) >= 0
            || extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("L'estensione del file non è valida.", nameof(fileExtension));
        }

        return extension;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Cleanup is best effort; the original error is more important.
        }
        catch (UnauthorizedAccessException)
        {
            // Cleanup is best effort; the original error is more important.
        }
    }
}
