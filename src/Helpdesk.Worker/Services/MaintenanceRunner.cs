using System.Net;
using System.Text;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Dashboard.Dtos;
using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Helpdesk.Worker.Services;

/// <summary>
/// Contains the "real work" of the worker so it can be reused both by the
/// BackgroundService loop and by a one-shot run (dotnet run -- --run-once).
/// </summary>
public sealed class MaintenanceRunner(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> options,
    IDateTimeProvider clock,
    ILogger<MaintenanceRunner> logger)
{
    private DateTimeOffset? _lastSummarySentAtUtc;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.UtcNow;

        using var scope = scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

        var closedTickets = 0;

        if (!settings.DisableAutoClose)
        {
            closedTickets = await mediator.Send(
                new CloseInactiveTicketsCommand(settings.InactiveTicketDays),
                cancellationToken);

            if (closedTickets > 0)
            {
                logger.LogInformation(
                    "Chiusura automatica: {Count} ticket inattivi da più di {Days} giorni.",
                    closedTickets,
                    settings.InactiveTicketDays);
            }
        }

        var shouldSendSummary =
            now.Hour >= settings.SummaryHourUtc &&
            (_lastSummarySentAtUtc is null || _lastSummarySentAtUtc.Value.UtcDateTime.Date < now.UtcDateTime.Date);

        if (!shouldSendSummary)
        {
            return;
        }

        var summary = await mediator.Send(
            new GetDashboardSummaryQuery(settings.InactiveTicketDays),
            cancellationToken);

        var message = new EmailMessage(
            settings.SummaryRecipient,
            $"[Helpdesk] Riepilogo giornaliero - {now:dd/MM/yyyy}",
            BuildSummaryHtml(summary, closedTickets, now));

        await emailService.SendAsync(message, cancellationToken);
        _lastSummarySentAtUtc = now;

        logger.LogInformation("Riepilogo giornaliero inviato a {Recipient}.", settings.SummaryRecipient);
    }

    private static string BuildSummaryHtml(DailySummaryDto summary, int closedTickets, DateTimeOffset now)
    {
        var html = new StringBuilder();
        html.AppendLine("<h2>Riepilogo giornaliero IT Helpdesk</h2>");
        html.AppendLine($"<p>Generato il {now:dd/MM/yyyy HH:mm} UTC.</p>");
        html.AppendLine("<h3>Ticket</h3>");
        html.AppendLine("<ul>");
        html.AppendLine($"<li>Aperti / in lavorazione: <strong>{summary.OpenTickets}</strong></li>");
        html.AppendLine($"<li>Non assegnati: <strong>{summary.UnassignedTickets}</strong></li>");
        html.AppendLine($"<li>Risolti nelle ultime 24 ore: <strong>{summary.ResolvedLast24Hours}</strong></li>");
        html.AppendLine($"<li>Inattivi da oltre la soglia: <strong>{summary.InactiveTickets}</strong></li>");
        html.AppendLine($"<li>Chiusi automaticamente in questo ciclo: <strong>{closedTickets}</strong></li>");
        html.AppendLine("</ul>");

        html.AppendLine("<h3>Asset</h3>");
        html.AppendLine("<ul>");
        html.AppendLine($"<li>Assegnati: <strong>{summary.AssignedAssets}</strong></li>");
        html.AppendLine($"<li>Disponibili: <strong>{summary.AvailableAssets}</strong></li>");
        html.AppendLine($"<li>In riparazione: <strong>{summary.UnderRepairAssets}</strong></li>");
        html.AppendLine("</ul>");

        if (summary.OldestOpenTickets.Count > 0)
        {
            html.AppendLine("<h3>Ticket aperti più vecchi</h3>");
            html.AppendLine("<table border=\"1\" cellpadding=\"6\" cellspacing=\"0\">");
            html.AppendLine("<tr><th>Titolo</th><th>Priorità</th><th>Stato</th><th>Aperto il</th><th>Assegnato a</th></tr>");

            foreach (var ticket in summary.OldestOpenTickets)
            {
                var title = WebUtility.HtmlEncode(ticket.Title);
                var priority = WebUtility.HtmlEncode(ticket.Priority.ToString());
                var status = WebUtility.HtmlEncode(ticket.Status.ToString());
                var assignedTo = ticket.AssignedToName is null
                    ? "Non assegnato"
                    : WebUtility.HtmlEncode(ticket.AssignedToName);

                html.AppendLine(
                    $"<tr><td>{title}</td><td>{priority}</td><td>{status}</td><td>{ticket.CreatedAtUtc:dd/MM/yyyy}</td><td>{assignedTo}</td></tr>");
            }

            html.AppendLine("</table>");
        }

        html.AppendLine("<p>-- Helpdesk Worker</p>");
        return html.ToString();
    }
}
