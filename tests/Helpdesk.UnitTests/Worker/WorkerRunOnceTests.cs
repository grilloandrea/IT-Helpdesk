using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Helpdesk.Worker.Services;
using Moq;

namespace Helpdesk.UnitTests.Worker;

public class WorkerRunOnceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunAsync_SuccessfulCycle_WritesCompletionMessageAndRunsOnce()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose(1);
        harness.SetupSummary();
        using var output = new StringWriter();

        await WorkerRunOnce.RunAsync(harness.Runner, output, CancellationToken.None);

        Assert.Contains("Ciclo di manutenzione eseguito. Uscita (--run-once).", output.ToString());
        Assert.Single(harness.Email.Messages);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<CloseInactiveTicketsCommand>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunAsync_BeforeSummaryHour_RunsAutoCloseWithoutSendingEmail()
    {
        using var harness = new WorkerTestHarness(
            new DateTimeOffset(2026, 1, 15, 7, 0, 0, TimeSpan.Zero),
            WorkerTestHarness.DefaultOptions(options => options.SummaryHourUtc = 8));
        harness.SetupAutoClose(2);
        harness.SetupSummary();
        using var output = new StringWriter();

        await WorkerRunOnce.RunAsync(harness.Runner, output, CancellationToken.None);

        Assert.Contains("Ciclo di manutenzione eseguito. Uscita (--run-once).", output.ToString());
        Assert.Equal(0, harness.Email.Attempts);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<CloseInactiveTicketsCommand>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RunAsync_WhenEmailFails_PropagatesExceptionWithoutCompletionMessage()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary();
        harness.Email.FailuresRemaining = 1;
        harness.Email.FailureException = new InvalidOperationException("Invio email fallito.");
        using var output = new StringWriter();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => WorkerRunOnce.RunAsync(harness.Runner, output, CancellationToken.None));

        Assert.Equal("Invio email fallito.", exception.Message);
        Assert.Equal(string.Empty, output.ToString());
        Assert.Equal(1, harness.Email.Attempts);
        Assert.Empty(harness.Email.Messages);
    }
}
