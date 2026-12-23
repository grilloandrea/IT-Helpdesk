using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Application.Dashboard.Dtos;
using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;
using Helpdesk.Application.Tickets.Commands.CloseInactiveTickets;
using Helpdesk.Worker;
using Helpdesk.Worker.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Helpdesk.UnitTests.Worker;

public class MaintenanceRunnerTests
{
    [Fact]
    public async Task RunAsync_SendsSummaryOncePerDay_WithFakeEmailService()
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<CloseInactiveTicketsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        mediator
            .Setup(m => m.Send(It.IsAny<GetDashboardSummaryQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DailySummaryDto(1, 0, 0, 0, 1, 0, 0, []));

        var emailService = new FakeEmailService();
        var services = new ServiceCollection();
        services.AddSingleton(mediator.Object);
        services.AddSingleton<IEmailService>(emailService);

        using var provider = services.BuildServiceProvider();
        var clock = new Mock<IDateTimeProvider>();
        clock
            .SetupGet(provider => provider.UtcNow)
            .Returns(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));
        var runner = new MaintenanceRunner(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new WorkerOptions
            {
                SummaryHourUtc = 0,
                SummaryRecipient = "admin@example.invalid",
                DisableAutoClose = false
            }),
            clock.Object,
            NullLogger<MaintenanceRunner>.Instance);

        await runner.RunAsync(CancellationToken.None);
        await runner.RunAsync(CancellationToken.None);

        var message = Assert.Single(emailService.Messages);
        Assert.Equal("admin@example.invalid", message.To);
        Assert.Contains("Riepilogo giornaliero", message.Subject);
        Assert.True(message.IsHtml);
    }

    private sealed class FakeEmailService : IEmailService
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
