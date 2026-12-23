using FluentValidation;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Dashboard.Dtos;
using Helpdesk.Application.Tickets;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;

/// <summary>
/// Aggregated numbers used by the dashboard endpoint and by the daily email
/// sent from the Worker Service.
/// </summary>
public sealed record GetDashboardSummaryQuery(int InactiveDays = 30) : IRequest<DailySummaryDto>;

public sealed class GetDashboardSummaryQueryValidator : AbstractValidator<GetDashboardSummaryQuery>
{
    public const int MaxInactiveDays = 3650;

    public GetDashboardSummaryQueryValidator()
    {
        RuleFor(x => x.InactiveDays)
            .InclusiveBetween(1, MaxInactiveDays)
            .WithMessage($"Il numero di giorni di inattività deve essere compreso tra 1 e {MaxInactiveDays}.");
    }
}

public sealed class GetDashboardSummaryQueryHandler(
    IApplicationDbContext dbContext,
    IUserDirectory userDirectory,
    IDateTimeProvider clock)
    : IRequestHandler<GetDashboardSummaryQuery, DailySummaryDto>
{
    public async Task<DailySummaryDto> Handle(GetDashboardSummaryQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var staleCutoff = now.AddDays(-request.InactiveDays);
        var lastDay = now.AddHours(-24);

        var openTickets = await dbContext.Tickets
            .CountAsync(t => t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved, cancellationToken);

        var unassignedTickets = await dbContext.Tickets
            .CountAsync(t => t.AssignedToUserId == null &&
                             t.Status != TicketStatus.Closed &&
                             t.Status != TicketStatus.Resolved, cancellationToken);

        var resolvedLast24Hours = await dbContext.Tickets
            .CountAsync(t => t.Status == TicketStatus.Resolved && t.UpdatedAtUtc >= lastDay, cancellationToken);

        var inactiveTickets = await dbContext.Tickets
            .CountAsync(t => t.Status != TicketStatus.Closed && t.LastActivityAtUtc < staleCutoff, cancellationToken);

        var assignedAssets = await dbContext.Assets.CountAsync(a => a.Status == AssetStatus.Assigned, cancellationToken);
        var availableAssets = await dbContext.Assets.CountAsync(a => a.Status == AssetStatus.Available, cancellationToken);
        var underRepairAssets = await dbContext.Assets.CountAsync(a => a.Status == AssetStatus.UnderRepair, cancellationToken);

        var oldestTickets = await dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved)
            .OrderBy(t => t.CreatedAtUtc)
            .Take(5)
            .ToListAsync(cancellationToken);

        var userIds = oldestTickets
            .SelectMany(t => new[] { t.CreatedByUserId, t.AssignedToUserId ?? Guid.Empty })
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        IReadOnlyList<UserInfo> users = await userDirectory.GetByIdsAsync(userIds, cancellationToken);
        var userMap = users.ToDictionary(u => u.Id);

        return new DailySummaryDto(
            openTickets,
            unassignedTickets,
            resolvedLast24Hours,
            inactiveTickets,
            assignedAssets,
            availableAssets,
            underRepairAssets,
            oldestTickets.Select(t => TicketMapping.ToSummary(t, userMap)).ToList());
    }
}
