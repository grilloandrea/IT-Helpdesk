using Helpdesk.Api.Contracts;
using Helpdesk.Application.Tickets.Commands.AddTicketComment;
using Helpdesk.Application.Tickets.Commands.AssignTicket;
using Helpdesk.Application.Tickets.Commands.CreateTicket;
using Helpdesk.Application.Tickets.Commands.UpdateTicketStatus;
using Helpdesk.Application.Tickets.Queries.GetTicketById;
using Helpdesk.Application.Tickets.Queries.GetTickets;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize]
public sealed class TicketsController(IMediator mediator) : ControllerBase
{
    /// <summary>Elenca i ticket visibili all'utente corrente (con filtri opzionali).</summary>
    [HttpGet]
    public async Task<IActionResult> GetTickets(
        [FromQuery] TicketStatus? status,
        [FromQuery] TicketPriority? priority,
        [FromQuery] bool? assignedToMe,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(
            new GetTicketsQuery(status, priority, assignedToMe, search),
            cancellationToken));

    /// <summary>Dettaglio di un ticket con i commenti.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetTicketByIdQuery(id), cancellationToken));

    /// <summary>Apre un nuovo ticket.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreateTicketCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    /// <summary>Assegna il ticket a un tecnico (solo Admin o Tecnico).</summary>
    [HttpPut("{id:guid}/assign")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> Assign(Guid id, AssignTicketRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new AssignTicketCommand(id, request.TechnicianUserId), cancellationToken);
        return NoContent();
    }

    /// <summary>Cambia lo stato del ticket (solo Admin o Tecnico).</summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> UpdateStatus(Guid id, UpdateTicketStatusRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(
            new UpdateTicketStatusCommand(id, request.Status, request.ResolutionNotes),
            cancellationToken);
        return NoContent();
    }

    /// <summary>Aggiunge un commento al ticket (proprietario, tecnico o admin).</summary>
    [HttpPost("{id:guid}/comments")]
    public async Task<IActionResult> AddComment(Guid id, AddCommentRequest request, CancellationToken cancellationToken)
    {
        var commentId = await mediator.Send(
            new AddTicketCommentCommand(id, request.Body),
            cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id = commentId });
    }
}
