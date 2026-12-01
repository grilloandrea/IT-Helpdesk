using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Commands.UpdateTicketStatus;

public sealed record UpdateTicketStatusCommand(
    Guid TicketId,
    TicketStatus Status,
    string? ResolutionNotes = null) : IRequest<Unit>;

public sealed class UpdateTicketStatusCommandValidator : AbstractValidator<UpdateTicketStatusCommand>
{
    public UpdateTicketStatusCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum().WithMessage("Lo stato non è valido.");
        RuleFor(x => x.ResolutionNotes).MaximumLength(2000);
    }
}

public sealed class UpdateTicketStatusCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<UpdateTicketStatusCommand, Unit>
{
    public async Task<Unit> Handle(UpdateTicketStatusCommand request, CancellationToken cancellationToken)
    {
        var ticket = await dbContext.Tickets
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        var now = clock.UtcNow;
        var previousStatus = ticket.Status;
        ticket.ChangeStatus(request.Status, now, request.ResolutionNotes);

        if (ticket.Status != previousStatus)
        {
            AuditTrail.Record(
                dbContext,
                now,
                currentUser,
                AuditAction.TicketStatusChanged,
                AuditResourceType.Ticket,
                ticket.Id,
                AuditMetadata.Create(new Dictionary<string, string?>
                {
                    ["fromStatus"] = previousStatus.ToString(),
                    ["toStatus"] = ticket.Status.ToString()
                }));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
