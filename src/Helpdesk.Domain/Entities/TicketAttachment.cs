using Helpdesk.Domain.Common;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

/// <summary>
/// Metadata of a file attached to a ticket. The binary content is stored by the
/// configured attachment storage and referenced through an internal random key.
/// </summary>
public class TicketAttachment : Entity
{
    /// <summary>Maximum accepted attachment size (10 MB).</summary>
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    /// <summary>Maximum accepted length for the original client file name.</summary>
    public const int MaxFileNameLength = 255;

    private static readonly Dictionary<string, string[]> AllowedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = ["image/png"],
            [".jpg"] = ["image/jpeg"],
            [".jpeg"] = ["image/jpeg"],
            [".gif"] = ["image/gif"],
            [".pdf"] = ["application/pdf"],
            [".txt"] = ["text/plain"],
            [".log"] = ["text/plain"],
            [".csv"] = ["text/csv", "text/plain"],
            [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"],
            [".xlsx"] = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"],
            [".zip"] = ["application/zip", "application/x-zip-compressed"]
        };

    public Guid TicketId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string StorageKey { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Ticket? Ticket { get; private set; }

    /// <summary>Extensions accepted by the API, exposed for documentation and validation messages.</summary>
    public static IReadOnlyCollection<string> AllowedExtensions
        => AllowedContentTypes.Keys.OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase).ToList();

    private TicketAttachment()
    {
        // Required by EF Core.
    }

    private TicketAttachment(
        Guid ticketId,
        Guid authorUserId,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string storageKey,
        DateTimeOffset now)
    {
        if (ticketId == Guid.Empty)
        {
            throw new DomainException("Il ticket dell'allegato è obbligatorio.");
        }

        if (authorUserId == Guid.Empty)
        {
            throw new DomainException("L'autore dell'allegato è obbligatorio.");
        }

        if (!IsSafeFileName(originalFileName))
        {
            throw new DomainException("Il nome del file non è valido.");
        }

        if (!IsAllowedExtension(originalFileName))
        {
            throw new DomainException(
                $"Tipo di file non consentito. Estensioni ammesse: {string.Join(", ", AllowedExtensions)}.");
        }

        if (!IsAllowedContentType(originalFileName, contentType))
        {
            throw new DomainException("Il tipo di contenuto del file non è consentito.");
        }

        if (sizeBytes is <= 0 or > MaxFileSizeBytes)
        {
            throw new DomainException(
                $"La dimensione del file deve essere compresa tra 1 byte e {MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        if (!IsSafeStorageKey(storageKey))
        {
            throw new DomainException("Il percorso di archiviazione del file non è valido.");
        }

        TicketId = ticketId;
        AuthorUserId = authorUserId;
        OriginalFileName = originalFileName.Trim();
        ContentType = contentType.Trim();
        SizeBytes = sizeBytes;
        StorageKey = storageKey.Trim();
        CreatedAtUtc = now;
    }

    public static TicketAttachment Create(
        Guid ticketId,
        Guid authorUserId,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string storageKey,
        DateTimeOffset now)
        => new(ticketId, authorUserId, originalFileName, contentType, sizeBytes, storageKey, now);

    /// <summary>
    /// A file name is accepted only when it is a plain name: no directories,
    /// no traversal segments and no characters that are invalid on the host OS.
    /// </summary>
    public static bool IsSafeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        var trimmed = fileName.Trim();

        return trimmed.Length <= MaxFileNameLength
            && trimmed.IndexOfAny(['/', '\\', '\0']) < 0
            && !trimmed.Contains("..", StringComparison.Ordinal)
            && !trimmed.Any(char.IsControl)
            && trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    public static bool IsAllowedExtension(string? fileName)
    {
        if (!IsSafeFileName(fileName))
        {
            return false;
        }

        var extension = Path.GetExtension(fileName!.Trim());
        return AllowedContentTypes.ContainsKey(extension);
    }

    public static bool IsAllowedContentType(string? fileName, string? contentType)
    {
        if (!IsAllowedExtension(fileName) || string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        var extension = Path.GetExtension(fileName!.Trim());

        return AllowedContentTypes.TryGetValue(extension, out var allowed)
            && allowed.Contains(contentType.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Storage keys are generated by the server and must stay inside the configured
    /// storage directory, so any path separator or traversal segment is rejected.
    /// </summary>
    public static bool IsSafeStorageKey(string? storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return false;
        }

        var trimmed = storageKey.Trim();

        return trimmed.Length <= 100
            && trimmed.IndexOfAny(['/', '\\', '\0']) < 0
            && !trimmed.Contains("..", StringComparison.Ordinal)
            && !trimmed.Any(char.IsControl)
            && trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }
}
