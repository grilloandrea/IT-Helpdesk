using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.Infrastructure.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>
    /// Registers Console or SMTP email delivery based on <c>Email:Provider</c>.
    /// Console is used when the setting is missing.
    /// </summary>
    public static IServiceCollection AddEmailServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));

        var configuredProvider = configuration[$"{EmailOptions.SectionName}:{nameof(EmailOptions.Provider)}"];
        var provider = string.IsNullOrWhiteSpace(configuredProvider)
            ? EmailProviders.Console
            : configuredProvider.Trim();

        if (provider.Equals(EmailProviders.Console, StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailService, ConsoleEmailService>();
            return services;
        }

        if (provider.Equals(EmailProviders.Smtp, StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailService, SmtpEmailService>();
            return services;
        }

        throw new InvalidOperationException(
            $"Email:Provider non valido: '{configuredProvider}'. Valori ammessi: {EmailProviders.Console}, {EmailProviders.Smtp}.");
    }
}
