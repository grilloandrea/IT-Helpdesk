using Helpdesk.Worker.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Helpdesk.Worker;

public sealed class DailyMaintenanceWorker(
    MaintenanceRunner runner,
    IOptions<WorkerOptions> options,
    ILogger<DailyMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Worker avviato. Controllo ogni {Minutes} minuti, soglia inattività {Days} giorni.",
            options.Value.CheckIntervalMinutes,
            options.Value.InactiveTicketDays);

        if (options.Value.RunOnStartup)
        {
            await SafeRunAsync(stoppingToken);
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.CheckIntervalMinutes)));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await SafeRunAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    internal async Task SafeRunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await runner.RunAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // A single failed cycle must not kill the background service.
            logger.LogError(exception, "Errore durante il ciclo di manutenzione.");
        }
    }
}
