using Helpdesk.Domain.Enums;

namespace Helpdesk.Application.Tickets.Dtos;

public sealed record TicketCommentDto(
    Guid Id,
    Guid AuthorUserId,
    string AuthorName,
    string Body,
    DateTimeOffset CreatedAtUtc);

public sealed record TicketDto(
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
    IReadOnlyList<TicketCommentDto> Comments);

public sealed record TicketSummaryDto(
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
