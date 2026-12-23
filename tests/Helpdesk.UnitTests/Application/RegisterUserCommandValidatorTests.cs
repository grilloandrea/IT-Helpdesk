using Helpdesk.Application.Auth.Commands.RegisterUser;
using Helpdesk.Domain.Constants;

namespace Helpdesk.UnitTests.Application;

public class RegisterUserCommandValidatorTests
{
    private readonly RegisterUserCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass()
    {
        var result = _validator.Validate(NewCommand());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RoleAtKnownValues_ShouldPass()
    {
        foreach (var role in new[] { Roles.Admin, Roles.Technician, Roles.EndUser, null })
        {
            var result = _validator.Validate(NewCommand(role: role));

            Assert.True(result.IsValid);
        }
    }

    [Fact]
    public void UnknownRole_ShouldFail()
    {
        var result = _validator.Validate(NewCommand(role: "SuperAdmin"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterUserCommand.Role));
    }

    [Fact]
    public void EmailAtMaximumLength_ShouldPass()
    {
        var email = new string('a', 51) + "@"
            + new string('b', 60) + "."
            + new string('c', 60) + "."
            + new string('d', 60) + "."
            + new string('e', 19);
        Assert.Equal(254, email.Length);

        var result = _validator.Validate(NewCommand(email: email));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmailOverMaximumLength_ShouldFail()
    {
        var email = new string('a', 260) + "@example.com";

        var result = _validator.Validate(NewCommand(email: email));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterUserCommand.Email));
    }

    [Fact]
    public void FieldsAtMaximumLength_ShouldPass()
    {
        var value = new string('A', 100);

        var result = _validator.Validate(NewCommand(
            firstName: value,
            lastName: value,
            department: value));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("firstName")]
    [InlineData("lastName")]
    [InlineData("department")]
    public void FieldOverMaximumLength_ShouldFail(string field)
    {
        var overLimit = new string('A', 101);
        var command = field switch
        {
            "firstName" => NewCommand(firstName: overLimit),
            "lastName" => NewCommand(lastName: overLimit),
            _ => NewCommand(department: overLimit)
        };

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("100"));
    }

    [Fact]
    public void PasswordBelowMinimumLength_ShouldFail()
    {
        var result = _validator.Validate(NewCommand(password: "Abc123!"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterUserCommand.Password));
    }

    [Fact]
    public void PasswordAtMinimumLength_ShouldPass()
    {
        var result = _validator.Validate(NewCommand(password: "Abcdef1!"));

        Assert.True(result.IsValid);
    }

    private static RegisterUserCommand NewCommand(
        string email = "nuovo.utente@example.com",
        string password = "Integration123!",
        string firstName = "Nuovo",
        string lastName = "Utente",
        string department = "QA",
        string? role = null)
        => new(email, password, firstName, lastName, department, role);
}
