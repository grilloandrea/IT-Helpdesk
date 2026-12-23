namespace Helpdesk.Web.Models;

public sealed record LoginRequest(string Email, string Password);

public sealed record RegisterRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record AuthResponse(
    string Token,
    DateTimeOffset ExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    UserProfile User);

public sealed record UserProfile(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Department,
    IReadOnlyList<string> Roles)
{
    public string FullName => $"{FirstName} {LastName}".Trim();

    public bool IsInRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);
}

public sealed record StoredSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    UserProfile User)
{
    public static StoredSession From(AuthResponse response)
        => new(
            response.Token,
            response.RefreshToken,
            response.ExpiresAtUtc,
            response.RefreshTokenExpiresAtUtc,
            response.User);

    public StoredSession WithUser(UserProfile user) => this with { User = user };
}

public sealed record SessionInfo(
    DateTimeOffset AccessTokenExpiresAtUtc,
    DateTimeOffset RefreshTokenExpiresAtUtc);

public sealed record AuthResult(
    bool Succeeded,
    string? Error,
    UserProfile? User,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public static AuthResult Success(UserProfile user) => new(true, null, user);

    public static AuthResult Failure(string error) => new(false, error, null);

    public static AuthResult Failure(
        string error,
        IReadOnlyDictionary<string, string[]> fieldErrors)
        => new(false, error, null, fieldErrors);
}
