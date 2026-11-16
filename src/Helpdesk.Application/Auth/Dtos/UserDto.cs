using Helpdesk.Application.Common.Models;

namespace Helpdesk.Application.Auth.Dtos;

public sealed record UserDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Department,
    IReadOnlyList<string> Roles)
{
    public static UserDto From(UserInfo user)
        => new(user.Id, user.Email, user.FirstName, user.LastName, user.Department, user.Roles);
}
