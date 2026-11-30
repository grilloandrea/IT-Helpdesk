namespace Helpdesk.Application.Auth.Dtos;

public sealed record AuthResponseDto(
    string Token,
    DateTimeOffset ExpiresAtUtc,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    UserDto User);
