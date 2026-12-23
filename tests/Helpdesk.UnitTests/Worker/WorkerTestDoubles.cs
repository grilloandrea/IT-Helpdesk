using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Dashboard.Dtos;
using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.Worker;
using Helpdesk.Worker.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace Helpdesk.UnitTests.Worker;

internal sealed class WorkerTestHarness : IDisposable
{
    private readonly ServiceProvider _provider;

    public WorkerTestHarness(DateTimeOffset now, WorkerOptions? options = null)
    {
        Clock = new FakeClock(now);
        Mediator = new Mock<IMediator>();
        Email = new FakeEmailService();
        RunnerLogger = new CapturingLogger<MaintenanceRunner>();

        var services = new ServiceCollection();
        services.AddSingleton(Mediator.Object);
        services.AddSingleton<IEmailService>(Email);
        _provider = services.BuildServiceProvider();

        Runner = new MaintenanceRunner(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options ?? DefaultOptions()),
            Clock,
            RunnerLogger);
    }

    public FakeClock Clock { get; }
    public Mock<IMediator> Mediator { get; }
    public FakeEmailService Email { get; }
    public CapturingLogger<MaintenanceRunner> RunnerLogger { get; }
    public MaintenanceRunner Runner { get; }

    public static WorkerOptions DefaultOptions(Action<WorkerOptions>? configure = null)
    {
        var options = new WorkerOptions
        {
            InactiveTicketDays = 30,
            SummaryHourUtc = 8,
            SummaryRecipient = "admin@example.invalid",
            RunOnStartup = false,
            CheckIntervalMinutes = 60,
            DisableAutoClose = false
        };

        configure?.Invoke(options);
        return options;
    }

    public static DailySummaryDto EmptySummary()
        => new(1, 0, 0, 0, 1, 0, 0, []);

    public static DailySummaryDto SummaryWithOldestTicket(string title, string? assignedToName)
    {
        var ticket = new TicketSummaryDto(
            Guid.NewGuid(),
            title,
            TicketStatus.InProgress,
            TicketPriority.High,
            Guid.NewGuid(),
            "Mario Rossi",
            assignedToName is null ? null : Guid.NewGuid(),
            assignedToName,
            new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero));

        return new DailySummaryDto(1, 0, 0, 0, 1, 0, 0, [ticket]);
    }

    public void SetupAutoClose(int count = 0)
    {
        Mediator
            .Setup(m => m.Send(It.IsAny<CloseInactiveTicketsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(count);
    }

    public void SetupSummary(DailySummaryDto? summary = null)
    {
        Mediator
            .Setup(m => m.Send(It.IsAny<GetDashboardSummaryQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary ?? EmptySummary());
    }

    public void Dispose() => _provider.Dispose();
}

internal sealed class FakeClock(DateTimeOffset now) : IDateTimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = now;
}

internal sealed class FakeEmailService : IEmailService
{
    public List<EmailMessage> Messages { get; } = [];
    public int Attempts { get; private set; }
    public int FailuresRemaining { get; set; }
    public Exception? FailureException { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Attempts++;

        if (FailuresRemaining > 0)
        {
            FailuresRemaining--;
            throw FailureException ?? new InvalidOperationException("Invio email fallito.");
        }

        Messages.Add(message);
        return Task.CompletedTask;
    }
}

internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        if (exception is not null)
        {
            message = $"{message} {exception}";
        }

        Messages.Add(message);
    }
}
