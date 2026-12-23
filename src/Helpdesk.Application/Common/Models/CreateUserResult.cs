namespace Helpdesk.Application.Common.Models;

public sealed record CreateUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department,
    string Role);

public sealed record CreateUserResult(
    bool Succeeded,
    IReadOnlyList<string> Errors,
    UserInfo? User)
{
    public static CreateUserResult Success(UserInfo user)
        => new(true, [], user);

    public static CreateUserResult Failure(params string[] errors)
        => new(false, errors, null);
}
