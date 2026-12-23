namespace Helpdesk.Worker.Services;

/// <summary>
/// Executes a single maintenance cycle for the --run-once command line mode.
/// Failures propagate so the process exits with a non-zero exit code.
/// </summary>
public static class WorkerRunOnce
{
    public static async Task RunAsync(
        MaintenanceRunner runner,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(output);

        await runner.RunAsync(cancellationToken);
        await output.WriteLineAsync("Ciclo di manutenzione eseguito. Uscita (--run-once).");
    }
}
