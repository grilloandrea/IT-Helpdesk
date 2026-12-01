using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using MediatR;

namespace Helpdesk.Application.Tickets.Commands.CreateTicket;

public sealed record CreateTicketCommand(
    string Title,
    string Description,
    TicketPriority Priority) : IRequest<Guid>;

public sealed class CreateTicketCommandValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Il titolo è obbligatorio.")
            .MaximumLength(200).WithMessage("Il titolo non può superare 200 caratteri.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("La descrizione è obbligatoria.")
            .MaximumLength(4000).WithMessage("La descrizione non può superare 4000 caratteri.");

        RuleFor(x => x.Priority)
            .IsInEnum().WithMessage("La priorità non è valida.");
    }
}

public sealed class CreateTicketCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CreateTicketCommand, Guid>
{
    public async Task<Guid> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per aprire un ticket.");

        var now = clock.UtcNow;
        var ticket = Ticket.Create(
            request.Title,
            request.Description,
            request.Priority,
            userId,
            now);

        dbContext.Tickets.Add(ticket);

        AuditTrail.Record(
            dbContext,
            now,
            currentUser,
            AuditAction.TicketCreated,
            AuditResourceType.Ticket,
            ticket.Id,
            AuditMetadata.Create(new Dictionary<string, string?>
            {
                ["priority"] = ticket.Priority.ToString(),
                ["status"] = ticket.Status.ToString()
            }));

        await dbContext.SaveChangesAsync(cancellationToken);

        return ticket.Id;
    }
}
