using Helpdesk.Application.Tickets.Dtos;

namespace Helpdesk.Application.Dashboard.Dtos;

public sealed record DailySummaryDto(
    int OpenTickets,
    int UnassignedTickets,
    int ResolvedLast24Hours,
    int InactiveTickets,
    int AssignedAssets,
    int AvailableAssets,
    int UnderRepairAssets,
    IReadOnlyList<TicketSummaryDto> OldestOpenTickets);
