using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Commands.AssignTicket;

public sealed record AssignTicketCommand(Guid TicketId, Guid TechnicianUserId) : IRequest<Unit>;

public sealed class AssignTicketCommandValidator : AbstractValidator<AssignTicketCommand>
{
    public AssignTicketCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.TechnicianUserId).NotEmpty().WithMessage("Seleziona un tecnico.");
    }
}

public sealed class AssignTicketCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory,
    IDateTimeProvider clock)
    : IRequestHandler<AssignTicketCommand, Unit>
{
    public async Task<Unit> Handle(AssignTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await dbContext.Tickets
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        var technician = await userDirectory.FindByIdAsync(request.TechnicianUserId, cancellationToken)
            ?? throw new DomainException("Il tecnico selezionato non esiste.");

        if (!technician.Roles.Contains(Roles.Technician))
        {
            throw new DomainException("L'utente selezionato non ha il ruolo di Tecnico.");
        }

        var now = clock.UtcNow;
        var previousAssignedToUserId = ticket.AssignedToUserId;
        ticket.AssignTo(technician.Id, now);

        AuditTrail.Record(
            dbContext,
            now,
            currentUser,
            AuditAction.TicketAssigned,
            AuditResourceType.Ticket,
            ticket.Id,
            AuditMetadata.Create(new Dictionary<string, string?>
            {
                ["assignedToUserId"] = technician.Id.ToString(),
                ["previousAssignedToUserId"] = previousAssignedToUserId?.ToString(),
                ["status"] = ticket.Status.ToString()
            }));

        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
