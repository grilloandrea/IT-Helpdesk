using Helpdesk.Infrastructure.Security;

namespace Helpdesk.UnitTests.Infrastructure;

public sealed class JwtSettingsTests
{
    [Fact]
    public void ValidateForEnvironment_NonProductionWithDefaultKey_DoesNotThrow()
    {
        var settings = new JwtSettings();

        settings.ValidateForEnvironment(isProduction: false);
    }

    [Fact]
    public void ValidateForEnvironment_ProductionWithDevelopmentKey_Throws()
    {
        var settings = new JwtSettings();

        var exception = Assert.Throws<InvalidOperationException>(
            () => settings.ValidateForEnvironment(isProduction: true));

        Assert.Contains("Jwt:Key", exception.Message);
    }

    [Fact]
    public void ValidateForEnvironment_ProductionWithShortKey_Throws()
    {
        var settings = new JwtSettings
        {
            Key = "short-key"
        };

        var exception = Assert.Throws<InvalidOperationException>(
            () => settings.ValidateForEnvironment(isProduction: true));

        Assert.Contains("almeno 32", exception.Message);
    }

    [Fact]
    public void ValidateForEnvironment_ProductionWithValidKey_DoesNotThrow()
    {
        var settings = new JwtSettings
        {
            Key = new string('a', 64)
        };

        settings.ValidateForEnvironment(isProduction: true);
    }
}
