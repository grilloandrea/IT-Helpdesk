namespace Helpdesk.Web.Models;

/// <summary>
/// Client-side mirror of the API ticket contract. The numeric values match the
/// server enums because the API serializes them as numbers.
/// </summary>
public enum TicketStatus
{
    New = 0,
    InProgress = 1,
    WaitingForUser = 2,
    Resolved = 3,
    Closed = 4
}

/// <summary>
/// Client-side mirror of the API ticket priority contract.
/// </summary>
public enum TicketPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public sealed record TicketSummary(
    Guid Id,
    string Title,
    TicketStatus Status,
    TicketPriority Priority,
    Guid CreatedByUserId,
    string CreatedByName,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastActivityAtUtc);

public sealed record TicketComment(
    Guid Id,
    Guid AuthorUserId,
    string AuthorName,
    string Body,
    DateTimeOffset CreatedAtUtc);

public sealed record TicketDetails(
    Guid Id,
    string Title,
    string Description,
    TicketStatus Status,
    TicketPriority Priority,
    Guid CreatedByUserId,
    string CreatedByName,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset LastActivityAtUtc,
    string? ResolutionNotes,
    IReadOnlyList<TicketComment> Comments);

public sealed record TicketAttachment(
    Guid Id,
    Guid TicketId,
    Guid AuthorUserId,
    string AuthorName,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateTicketRequest(string Title, string Description, TicketPriority Priority);

public sealed record AssignTicketRequest(Guid TechnicianUserId);

public sealed record UpdateTicketStatusRequest(TicketStatus Status, string? ResolutionNotes);

public sealed record AddCommentRequest(string Body);

public sealed record CreatedId(Guid Id);

public sealed record AttachmentDownload(string FileName, string ContentType, byte[] Content);

public sealed record UserSummary(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Department,
    IReadOnlyList<string> Roles)
{
    public string FullName => $"{FirstName} {LastName}".Trim();
}
