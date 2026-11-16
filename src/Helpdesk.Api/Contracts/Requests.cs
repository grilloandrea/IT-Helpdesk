using Helpdesk.Domain.Enums;

namespace Helpdesk.Api.Contracts;

public sealed record AssignTicketRequest(Guid TechnicianUserId);

public sealed record UpdateTicketStatusRequest(TicketStatus Status, string? ResolutionNotes);

public sealed record AddCommentRequest(string Body);

public sealed record AssignAssetRequest(Guid UserId);

public sealed record UpdateAssetStatusRequest(AssetStatus Status);
