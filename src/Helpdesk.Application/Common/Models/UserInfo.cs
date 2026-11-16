namespace Helpdesk.Application.Common.Models;

public sealed record UserInfo(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Department,
    IReadOnlyList<string> Roles)
{
    public string FullName => $"{FirstName} {LastName}".Trim();
}
