namespace Helpdesk.Application.Common.Models;

public sealed record RegisterUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department,
    string Role);

public sealed record AuthResult(
    bool Succeeded,
    IReadOnlyList<string> Errors,
    string? Token,
    DateTimeOffset? ExpiresAtUtc,
    string? RefreshToken,
    DateTimeOffset? RefreshTokenExpiresAtUtc,
    UserInfo? User)
{
    public static AuthResult Success(
        string token,
        DateTimeOffset expiresAtUtc,
        string refreshToken,
        DateTimeOffset refreshTokenExpiresAtUtc,
        UserInfo user)
        => new(true, [], token, expiresAtUtc, refreshToken, refreshTokenExpiresAtUtc, user);

    public static AuthResult Failure(params string[] errors)
        => new(false, errors, null, null, null, null, null);
}
