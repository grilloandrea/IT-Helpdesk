using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Commands.AddTicketComment;

public sealed record AddTicketCommentCommand(Guid TicketId, string Body) : IRequest<Guid>;

public sealed class AddTicketCommentCommandValidator : AbstractValidator<AddTicketCommentCommand>
{
    public AddTicketCommentCommandValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty();
        RuleFor(x => x.Body)
            .NotEmpty().WithMessage("Il commento non può essere vuoto.")
            .MaximumLength(4000);
    }
}

public sealed class AddTicketCommentCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<AddTicketCommentCommand, Guid>
{
    public async Task<Guid> Handle(AddTicketCommentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per commentare.");

        var ticket = await dbContext.Tickets
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        TicketAccess.EnsureCanAccess(ticket, userId, currentUser);

        var now = clock.UtcNow;
        var comment = ticket.AddComment(userId, request.Body, now);

        // The key is generated in memory, so the entity must be explicitly
        // marked as new instead of being discovered as an existing row.
        dbContext.TicketComments.Add(comment);

        AuditTrail.Record(
            dbContext,
            now,
            currentUser,
            AuditAction.TicketCommentAdded,
            AuditResourceType.Ticket,
            ticket.Id,
            AuditMetadata.Create(new Dictionary<string, string?>
            {
                ["commentId"] = comment.Id.ToString(),
                ["bodyLength"] = request.Body.Trim().Length.ToString()
            }));

        await dbContext.SaveChangesAsync(cancellationToken);

        return comment.Id;
    }
}
