using Helpdesk.Application.Auth.Commands.Login;

namespace Helpdesk.UnitTests.Application;

public class LoginCommandValidatorTests
{
    private readonly LoginCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass()
    {
        var result = _validator.Validate(new LoginCommand("utente@example.com", "Password123!"));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void OversizedEmail_ShouldFail()
    {
        var result = _validator.Validate(new LoginCommand(
            new string('a', 260) + "@example.com",
            "Password123!"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginCommand.Email));
    }

    [Fact]
    public void InvalidEmail_ShouldFail()
    {
        var result = _validator.Validate(new LoginCommand("non-una-email", "Password123!"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginCommand.Email));
    }

    [Fact]
    public void EmptyPassword_ShouldFail()
    {
        var result = _validator.Validate(new LoginCommand("utente@example.com", string.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginCommand.Password));
    }
}
