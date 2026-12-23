namespace Helpdesk.Web.Services;

/// <summary>
/// Normalizes post-login and post-registration redirects so only local absolute
/// paths are accepted. External URLs, protocol-relative paths, backslashes and
/// control characters fall back to the account page.
/// </summary>
public static class LocalReturnUrl
{
    public const string Default = "/account";

    public static string Normalize(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return Default;
        }

        var trimmed = returnUrl.Trim();
        var isLocal = trimmed.StartsWith('/')
            && !trimmed.StartsWith("//", StringComparison.Ordinal)
            && !trimmed.Contains('\\')
            && !trimmed.Any(char.IsControl);

        return isLocal ? trimmed : Default;
    }

    public static string WithReturnUrl(string path, string? returnUrl)
        => string.IsNullOrWhiteSpace(returnUrl)
            ? path
            : $"{path}?returnUrl={Uri.EscapeDataString(returnUrl)}";
}
