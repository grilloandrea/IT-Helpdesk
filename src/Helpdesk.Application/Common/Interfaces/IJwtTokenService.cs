using Helpdesk.Application.Common.Models;

namespace Helpdesk.Application.Common.Interfaces;

public interface IJwtTokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) CreateToken(UserInfo user);
}
