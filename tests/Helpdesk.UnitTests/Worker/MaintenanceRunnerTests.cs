using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Moq;

namespace Helpdesk.UnitTests.Worker;

public class MaintenanceRunnerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunAsync_AutoCloseEnabled_SendsCloseCommandAndReportsClosedCount()
    {
        using var harness = new WorkerTestHarness(
            Now,
            WorkerTestHarness.DefaultOptions(options =>
            {
                options.InactiveTicketDays = 30;
                options.DisableAutoClose = false;
            }));
        harness.SetupAutoClose(2);
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);

        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.Is<CloseInactiveTicketsCommand>(command => command.InactiveDays == 30),
                It.IsAny<CancellationToken>()),
            Times.Once);

        var message = Assert.Single(harness.Email.Messages);
        Assert.Contains("Chiusi automaticamente in questo ciclo: <strong>2</strong>", message.Body);
        Assert.Contains(
            "Chiusura automatica: 2 ticket inattivi da più di 30 giorni.",
            harness.RunnerLogger.Messages);
    }

    [Fact]
    public async Task RunAsync_AutoCloseDisabled_DoesNotSendCloseCommand()
    {
        using var harness = new WorkerTestHarness(
            Now,
            WorkerTestHarness.DefaultOptions(options => options.DisableAutoClose = true));
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);

        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<CloseInactiveTicketsCommand>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        var message = Assert.Single(harness.Email.Messages);
        Assert.Contains("Chiusi automaticamente in questo ciclo: <strong>0</strong>", message.Body);
    }

    [Fact]
    public async Task RunAsync_BeforeSummaryHour_RunsAutoCloseWithoutSendingSummary()
    {
        using var harness = new WorkerTestHarness(
            new DateTimeOffset(2026, 1, 15, 7, 59, 0, TimeSpan.Zero),
            WorkerTestHarness.DefaultOptions(options => options.SummaryHourUtc = 8));
        harness.SetupAutoClose();
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);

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
        Assert.Equal(0, harness.Email.Attempts);
        Assert.Empty(harness.Email.Messages);
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(9, 30)]
    public async Task RunAsync_AtOrAfterSummaryHour_SendsSummary(int hour, int minute)
    {
        using var harness = new WorkerTestHarness(
            new DateTimeOffset(2026, 1, 15, hour, minute, 0, TimeSpan.Zero),
            WorkerTestHarness.DefaultOptions(options => options.SummaryHourUtc = 8));
        harness.SetupAutoClose();
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);

        var message = Assert.Single(harness.Email.Messages);
        Assert.Equal("admin@example.invalid", message.To);
        Assert.Contains("Riepilogo giornaliero", message.Subject);
        Assert.True(message.IsHtml);
    }

    [Fact]
    public async Task RunAsync_SameProcessSameDay_SendsSummaryOnlyOnce()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);
        harness.Clock.UtcNow = Now.AddHours(13);
        await harness.Runner.RunAsync(CancellationToken.None);

        Assert.Single(harness.Email.Messages);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<CloseInactiveTicketsCommand>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task RunAsync_NextDay_SendsSummaryAgain()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary();

        await harness.Runner.RunAsync(CancellationToken.None);
        harness.Clock.UtcNow = Now.AddDays(1);
        await harness.Runner.RunAsync(CancellationToken.None);

        Assert.Equal(2, harness.Email.Messages.Count);
        Assert.Contains("15/01/2026", harness.Email.Messages[0].Subject);
        Assert.Contains("16/01/2026", harness.Email.Messages[1].Subject);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task RunAsync_EmailFailure_PropagatesAndRetriesOnNextCycle()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary();
        harness.Email.FailuresRemaining = 1;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Runner.RunAsync(CancellationToken.None));

        Assert.Equal(1, harness.Email.Attempts);
        Assert.Empty(harness.Email.Messages);

        await harness.Runner.RunAsync(CancellationToken.None);
        await harness.Runner.RunAsync(CancellationToken.None);

        Assert.Equal(2, harness.Email.Attempts);
        Assert.Single(harness.Email.Messages);
        harness.Mediator.Verify(
            mediator => mediator.Send(
                It.IsAny<GetDashboardSummaryQuery>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task RunAsync_SummaryHtml_EncodesUserControlledValues()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary(WorkerTestHarness.SummaryWithOldestTicket(
            "<script>alert('xss')</script>",
            "<img src=x onerror=alert(1)>"));

        await harness.Runner.RunAsync(CancellationToken.None);

        var body = Assert.Single(harness.Email.Messages).Body;
        Assert.DoesNotContain("<script>", body);
        Assert.DoesNotContain("<img", body);
        Assert.Contains("&lt;script&gt;", body);
        Assert.Contains("&lt;/script&gt;", body);
        Assert.Contains("&lt;img src=x onerror=alert(1)&gt;", body);
    }

    [Fact]
    public async Task RunAsync_LogsMetadataWithoutEmailBodyOrUserContent()
    {
        using var harness = new WorkerTestHarness(Now);
        harness.SetupAutoClose();
        harness.SetupSummary(WorkerTestHarness.SummaryWithOldestTicket(
            "SECRET_TITLE_MARKER",
            "SECRET_ASSIGNEE_MARKER"));

        await harness.Runner.RunAsync(CancellationToken.None);

        var logs = string.Join(Environment.NewLine, harness.RunnerLogger.Messages);
        Assert.Contains("Riepilogo giornaliero inviato a admin@example.invalid.", logs);
        Assert.DoesNotContain("SECRET_TITLE_MARKER", logs);
        Assert.DoesNotContain("SECRET_ASSIGNEE_MARKER", logs);
        Assert.DoesNotContain("<h2>", logs);
        Assert.DoesNotContain("password", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bearer ", logs, StringComparison.OrdinalIgnoreCase);
    }
}
