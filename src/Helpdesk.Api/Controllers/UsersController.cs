using Helpdesk.Application.Auth.Commands.CreateUser;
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

    /// <summary>
    /// Crea un utente con ruolo UtenteBase, Tecnico o Admin (solo Admin).
    /// Non restituisce e non persiste token di autenticazione per il nuovo utente.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> CreateUser(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await mediator.Send(command, cancellationToken);
        return Created("/api/users", user);
    }
}
