namespace Helpdesk.Application.Tickets.Dtos;

public sealed record TicketAttachmentDto(
    Guid Id,
    Guid TicketId,
    Guid AuthorUserId,
    string AuthorName,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAtUtc);

public sealed record TicketAttachmentDownloadDto(
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content);
