using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
public sealed class DashboardController(IMediator mediator) : ControllerBase
{
    /// <summary>Riepilogo aggregato per la dashboard (e per l'email giornaliera).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] int inactiveDays = 30, CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetDashboardSummaryQuery(inactiveDays), cancellationToken));
}
