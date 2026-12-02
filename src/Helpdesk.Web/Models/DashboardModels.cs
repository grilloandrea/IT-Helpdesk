namespace Helpdesk.Web.Models;

/// <summary>
/// Mirror of GET /api/dashboard/summary. Values are displayed as received from
/// the server and are never recalculated in the browser.
/// </summary>
public sealed record DashboardSummary(
    int OpenTickets,
    int UnassignedTickets,
    int ResolvedLast24Hours,
    int InactiveTickets,
    int AssignedAssets,
    int AvailableAssets,
    int UnderRepairAssets,
    IReadOnlyList<TicketSummary> OldestOpenTickets);
