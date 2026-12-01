using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Infrastructure.Email;
using Helpdesk.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Helpdesk.UnitTests.Infrastructure;

public class EmailServiceCollectionExtensionsTests
{
    [Fact]
    public void AddEmailServices_WithoutProvider_RegistersConsoleSender()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());

        using var scope = provider.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

        Assert.IsType<ConsoleEmailService>(emailService);
    }

    [Fact]
    public void AddEmailServices_WithSmtpProvider_RegistersSmtpSenderAndBindsOptions()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Email:Provider"] = "Smtp",
            ["Email:Smtp:Host"] = "smtp.example.invalid",
            ["Email:Smtp:Port"] = "2525",
            ["Email:Smtp:FromAddress"] = "helpdesk@example.invalid",
            ["Email:Smtp:TimeoutSeconds"] = "15"
        });

        using var scope = provider.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<EmailOptions>>().Value;

        Assert.IsType<SmtpEmailService>(emailService);
        Assert.Equal("smtp.example.invalid", options.Smtp.Host);
        Assert.Equal(2525, options.Smtp.Port);
        Assert.Equal("helpdesk@example.invalid", options.Smtp.FromAddress);
        Assert.Equal(15, options.Smtp.TimeoutSeconds);
    }

    [Fact]
    public void AddEmailServices_WithInvalidProvider_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:Provider"] = "SendGrid"
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddEmailServices(configuration));

        Assert.Contains("Email:Provider", exception.Message);
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<ConsoleEmailService>>(
            NullLogger<ConsoleEmailService>.Instance);
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<SmtpEmailService>>(
            NullLogger<SmtpEmailService>.Instance);
        services.AddEmailServices(configuration);

        return services.BuildServiceProvider();
    }
}
