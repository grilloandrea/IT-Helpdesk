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
}
