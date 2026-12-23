using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;

/// <summary>
/// Used by the Worker Service to close tickets that have had no activity for
/// too long. It returns the number of tickets closed.
/// </summary>
public sealed record CloseInactiveTicketsCommand(int InactiveDays = 30) : IRequest<int>;

public sealed class CloseInactiveTicketsCommandValidator : AbstractValidator<CloseInactiveTicketsCommand>
{
    public CloseInactiveTicketsCommandValidator()
    {
        RuleFor(x => x.InactiveDays)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Il numero di giorni di inattività deve essere almeno 1.");
    }
}

public sealed class CloseInactiveTicketsCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CloseInactiveTicketsCommand, int>
{
    private const string AutomaticResolutionNotes = "Chiuso automaticamente dal sistema per inattività prolungata.";

    public async Task<int> Handle(CloseInactiveTicketsCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var cutoff = now.AddDays(-request.InactiveDays);

        var tickets = await dbContext.Tickets
            .Where(t => t.Status != TicketStatus.Closed && t.LastActivityAtUtc < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var ticket in tickets)
        {
            var previousStatus = ticket.Status;
            var resolutionNotes = string.IsNullOrWhiteSpace(ticket.ResolutionNotes)
                ? AutomaticResolutionNotes
                : null;

            ticket.ChangeStatus(
                TicketStatus.Closed,
                now,
                resolutionNotes);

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
                    ["toStatus"] = ticket.Status.ToString(),
                    ["reason"] = "inactive"
                }));
        }

        if (tickets.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return tickets.Count;
    }
}
