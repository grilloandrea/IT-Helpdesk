namespace Helpdesk.Web.Models;

public sealed record CreateUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department,
    string Role);
