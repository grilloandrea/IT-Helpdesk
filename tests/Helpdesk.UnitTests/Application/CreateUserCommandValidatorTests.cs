using Helpdesk.Application.Auth.Commands.CreateUser;
using Helpdesk.Domain.Constants;

namespace Helpdesk.UnitTests.Application;

public class CreateUserCommandValidatorTests
{
    private readonly CreateUserCommandValidator _validator = new();

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.EndUser)]
    public void KnownRole_ShouldPass(string role)
    {
        var result = _validator.Validate(NewCommand(role));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyFields_ShouldFailForEachField()
    {
        var result = _validator.Validate(new CreateUserCommand(
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Email));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Password));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.FirstName));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.LastName));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Department));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Role));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]
    public void MissingOrUnknownRole_ShouldFail(string? role)
    {
        var result = _validator.Validate(NewCommand(role!));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Role));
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
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Email));
    }

    [Fact]
    public void InvalidEmail_ShouldFail()
    {
        var result = _validator.Validate(NewCommand(email: "non-una-email"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Email));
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
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(CreateUserCommand.Password));
    }

    [Fact]
    public void PasswordAtMinimumLength_ShouldPass()
    {
        var result = _validator.Validate(NewCommand(password: "Abcdef1!"));

        Assert.True(result.IsValid);
    }

    private static CreateUserCommand NewCommand(
        string role = Roles.Technician,
        string email = "nuovo.utente@example.com",
        string password = "Integration123!",
        string firstName = "Nuovo",
        string lastName = "Utente",
        string department = "QA")
        => new(email, password, firstName, lastName, department, role);
}
