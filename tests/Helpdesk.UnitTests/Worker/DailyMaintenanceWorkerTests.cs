using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Helpdesk.Worker;
using Helpdesk.Worker.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Helpdesk.UnitTests.Worker;

public class DailyMaintenanceWorkerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SafeRunAsync_WhenCycleFails_LogsErrorAndAllowsRetry()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary();
        harness.Email.FailuresRemaining = 1;

        var options = WorkerTestHarness.DefaultOptions();
        var logger = new CapturingLogger<DailyMaintenanceWorker>();
        var worker = new DailyMaintenanceWorker(harness.Runner, Options.Create(options), logger);

        await worker.SafeRunAsync(CancellationToken.None);

        Assert.Equal(1, harness.Email.Attempts);
        Assert.Empty(harness.Email.Messages);
        Assert.Contains(
            logger.Messages,
            message => message.Contains("Errore durante il ciclo di manutenzione.", StringComparison.Ordinal));

        await worker.SafeRunAsync(CancellationToken.None);

        Assert.Equal(2, harness.Email.Attempts);
        Assert.Single(harness.Email.Messages);
    }

    [Fact]
    public async Task SafeRunAsync_WhenEmailFails_DoesNotLogEmailBodyOrSecrets()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary(WorkerTestHarness.SummaryWithOldestTicket(
            "SECRET_TITLE_MARKER",
            "SECRET_ASSIGNEE_MARKER"));
        harness.Email.FailuresRemaining = 1;
        harness.Email.FailureException = new InvalidOperationException("Invio SMTP fallito.");

        var options = WorkerTestHarness.DefaultOptions();
        var logger = new CapturingLogger<DailyMaintenanceWorker>();
        var worker = new DailyMaintenanceWorker(harness.Runner, Options.Create(options), logger);

        await worker.SafeRunAsync(CancellationToken.None);

        var logs = string.Join(
            Environment.NewLine,
            logger.Messages.Concat(harness.RunnerLogger.Messages));
        Assert.Contains("Errore durante il ciclo di manutenzione.", logs);
        Assert.Contains("Invio SMTP fallito.", logs);
        Assert.DoesNotContain("SECRET_TITLE_MARKER", logs);
        Assert.DoesNotContain("SECRET_ASSIGNEE_MARKER", logs);
        Assert.DoesNotContain("<h2>", logs);
        Assert.DoesNotContain("password", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer ", logs, StringComparison.OrdinalIgnoreCase);
    }
}
