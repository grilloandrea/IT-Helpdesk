using FluentValidation;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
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

        var comment = ticket.AddComment(userId, request.Body, clock.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);

        return comment.Id;
    }
}
