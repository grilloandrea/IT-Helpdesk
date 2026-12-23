namespace Helpdesk.E2ETests.Infrastructure;

/// <summary>
/// Test user credentials and identity. The access token is only used for API
/// setup calls and is never printed or written to artifacts.
/// </summary>
public sealed class E2EUser
{
    public E2EUser(
        Guid id,
        string email,
        string password,
        string firstName,
        string lastName,
        string department,
        string accessToken)
    {
        Id = id;
        Email = email;
        Password = password;
        FirstName = firstName;
        LastName = lastName;
        Department = department;
        AccessToken = accessToken;
    }

    public Guid Id { get; }

    public string Email { get; }

    public string Password { get; }

    public string FirstName { get; }

    public string LastName { get; }

    public string Department { get; }

    public string FullName => $"{FirstName} {LastName}".Trim();

    internal string AccessToken { get; }
}
