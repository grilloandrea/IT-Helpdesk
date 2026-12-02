namespace Helpdesk.Infrastructure.Security;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "Helpdesk.Api";
    public string Audience { get; set; } = "Helpdesk.Client";

    /// <summary>
    /// HS256 signing key. Must be at least 32 characters. Override it with
    /// user-secrets or an environment variable outside of local development.
    /// </summary>
    public string Key { get; set; } = "CHANGE_ME_development_signing_key_1234567890";

    public int ExpiryMinutes { get; set; } = 480;

    /// <summary>
    /// Refresh token lifetime. Refresh tokens are rotated on every use.
    /// </summary>
    public int RefreshTokenExpiryDays { get; set; } = 14;

    /// <summary>
    /// Rejects development keys in Production. Other environments (Development and
    /// the integration test host) keep using the development defaults.
    /// </summary>
    public void ValidateForEnvironment(bool isProduction)
    {
        if (!isProduction)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException("Jwt:Issuer e Jwt:Audience devono essere configurati in produzione.");
        }

        if (string.IsNullOrWhiteSpace(Key) || Key.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:Key deve essere configurata con almeno 32 caratteri in produzione.");
        }

        if (Key.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
            || Key.Contains("change-me", StringComparison.OrdinalIgnoreCase)
            || Key.Contains("development-signing-key", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Jwt:Key contiene un valore di sviluppo e non può essere usata in produzione.");
        }
    }
}
