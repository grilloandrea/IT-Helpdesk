using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Helpdesk.Infrastructure.Email;

/// <summary>
/// SMTP email sender based on MailKit. It is selected with
/// <c>Email:Provider=Smtp</c>; Console remains the default for development and tests.
/// </summary>
public sealed class SmtpEmailService(
    IOptions<EmailOptions> options,
    ILogger<SmtpEmailService> logger) : IEmailService
{
    private const int MinimumTimeoutSeconds = 1;
    private const int MaximumTimeoutSeconds = 300;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var settings = options.Value.Smtp;
        var secureSocketOptions = ValidateSettings(settings);
        var timeoutSeconds = Math.Clamp(settings.TimeoutSeconds, MinimumTimeoutSeconds, MaximumTimeoutSeconds);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        using var client = new SmtpClient
        {
            Timeout = timeoutSeconds * 1000
        };

        try
        {
            var mimeMessage = BuildMessage(message, settings);

            await client.ConnectAsync(
                settings.Host.Trim(),
                settings.Port,
                secureSocketOptions,
                timeoutCts.Token);

            if (!string.IsNullOrWhiteSpace(settings.UserName))
            {
                await client.AuthenticateAsync(settings.UserName, settings.Password, timeoutCts.Token);
            }

            await client.SendAsync(mimeMessage, timeoutCts.Token);

            try
            {
                await client.DisconnectAsync(quit: true, timeoutCts.Token);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // The message was already accepted by the server; a failed QUIT
                // must not turn a successful send into a retryable failure.
                logger.LogWarning(
                    exception,
                    "Disconnessione SMTP non riuscita da {Host}:{Port}.",
                    settings.Host,
                    settings.Port);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            var timeoutException = new TimeoutException(
                $"Invio SMTP non completato entro {timeoutSeconds} secondi.",
                exception);

            logger.LogError(
                timeoutException,
                "Invio SMTP scaduto verso {Host}:{Port} dopo {TimeoutSeconds} secondi.",
                settings.Host,
                settings.Port,
                timeoutSeconds);

            throw timeoutException;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Invio SMTP fallito verso {Host}:{Port}.",
                settings.Host,
                settings.Port);

            throw;
        }
    }

    private static MimeMessage BuildMessage(EmailMessage message, SmtpOptions settings)
    {
        var fromName = string.IsNullOrWhiteSpace(settings.FromName) ? "IT Helpdesk" : settings.FromName.Trim();
        var mimeMessage = new MimeMessage();
        mimeMessage.From.Add(new MailboxAddress(fromName, settings.FromAddress));
        mimeMessage.To.Add(MailboxAddress.Parse(message.To));
        mimeMessage.Subject = message.Subject;

        var body = new BodyBuilder();
        if (message.IsHtml)
        {
            body.HtmlBody = message.Body;
        }
        else
        {
            body.TextBody = message.Body;
        }

        mimeMessage.Body = body.ToMessageBody();
        return mimeMessage;
    }

    private static SecureSocketOptions ValidateSettings(SmtpOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            throw new InvalidOperationException("Email:Smtp:Host non configurato.");
        }

        if (settings.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Email:Smtp:Port deve essere compresa tra 1 e 65535.");
        }

        if (settings.TimeoutSeconds is < MinimumTimeoutSeconds or > MaximumTimeoutSeconds)
        {
            throw new InvalidOperationException(
                $"Email:Smtp:TimeoutSeconds deve essere compreso tra {MinimumTimeoutSeconds} e {MaximumTimeoutSeconds}.");
        }

        if (string.IsNullOrWhiteSpace(settings.FromAddress))
        {
            throw new InvalidOperationException("Email:Smtp:FromAddress non configurato.");
        }

        if (!Enum.TryParse<SecureSocketOptions>(settings.TlsMode, ignoreCase: true, out var secureSocketOptions))
        {
            throw new InvalidOperationException(
                $"Email:Smtp:TlsMode non valido: '{settings.TlsMode}'. Valori ammessi: None, Auto, SslOnConnect, StartTls, StartTlsWhenAvailable.");
        }

        return secureSocketOptions;
    }
}
