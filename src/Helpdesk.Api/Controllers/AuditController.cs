using Helpdesk.Application.Audit.Queries.GetAuditEvents;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Roles = Roles.Admin)]
public sealed class AuditController(IMediator mediator) : ControllerBase
{
    /// <summary>Consulta l'audit trail con filtri e paginazione (solo Admin).</summary>
    [HttpGet]
    public async Task<IActionResult> GetEvents(
        [FromQuery] AuditAction? action = null,
        [FromQuery] AuditResourceType? resourceType = null,
        [FromQuery] Guid? actorUserId = null,
        [FromQuery] Guid? resourceId = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(
            new GetAuditEventsQuery(
                action,
                resourceType,
                actorUserId,
                resourceId,
                fromUtc,
                toUtc,
                page,
                pageSize),
            cancellationToken));
}
