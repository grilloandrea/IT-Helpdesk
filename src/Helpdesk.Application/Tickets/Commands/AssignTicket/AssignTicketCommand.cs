using FluentValidation;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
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

        ticket.AssignTo(technician.Id, clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
