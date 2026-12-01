namespace Helpdesk.Infrastructure.Email;

/// <summary>
/// Email delivery configuration. The provider is selected with
/// <c>Email:Provider</c> and defaults to Console for local development and tests.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = EmailProviders.Console;

    public SmtpOptions Smtp { get; set; } = new();
}

public static class EmailProviders
{
    public const string Console = "Console";
    public const string Smtp = "Smtp";
}

/// <summary>
/// SMTP connection settings. Secret values (UserName, Password) must come from
/// user-secrets or environment variables, never from the repository.
/// </summary>
public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;

    /// <summary>
    /// One of the MailKit SecureSocketOptions names: None, Auto, SslOnConnect,
    /// StartTls, StartTlsWhenAvailable.
    /// </summary>
    public string TlsMode { get; set; } = "StartTls";

    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = "helpdesk@example.invalid";
    public string FromName { get; set; } = "IT Helpdesk";

    /// <summary>Network timeout in seconds (1-300).</summary>
    public int TimeoutSeconds { get; set; } = 30;
}
