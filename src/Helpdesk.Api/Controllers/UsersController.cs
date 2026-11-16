using Helpdesk.Application.Auth.Queries.GetUsers;
using Helpdesk.Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
public sealed class UsersController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Elenca gli utenti. Gli Admin vedono tutti, i Tecnici solo i Tecnici.
    /// Il filtro opzionale ?role=... restringe ulteriormente.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetUsers([FromQuery] string? role, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetUsersQuery(role), cancellationToken));
}
