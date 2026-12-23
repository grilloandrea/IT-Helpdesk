using Helpdesk.Application.Assets.Commands.CreateAsset;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class CreateAssetCommandValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Validate_RequiredFieldsOnly_IsValid()
    {
        var result = Validator().Validate(new CreateAssetCommand(
            "LAP-100",
            "Dell Latitude",
            AssetCategory.Laptop));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_PurchaseDateToday_IsValid()
    {
        var result = Validator().Validate(Command(new DateOnly(2026, 1, 1)));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_PurchaseDateInThePast_IsValid()
    {
        var result = Validator().Validate(Command(new DateOnly(2025, 12, 31)));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_PurchaseDateTomorrow_IsInvalid()
    {
        var result = Validator().Validate(Command(new DateOnly(2026, 1, 2)));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(CreateAssetCommand.PurchaseDate), error.PropertyName);
        Assert.Contains("non può essere nel futuro", error.ErrorMessage);
    }

    [Fact]
    public void Validate_BlankOptionalFields_IsValid()
    {
        var result = Validator().Validate(new CreateAssetCommand(
            "LAP-100",
            "Dell Latitude",
            AssetCategory.Laptop,
            "   ",
            string.Empty,
            "  ",
            null));

        Assert.True(result.IsValid);
    }

    private static CreateAssetCommand Command(DateOnly? purchaseDate)
        => new(
            "LAP-100",
            "Dell Latitude",
            AssetCategory.Laptop,
            "Dell",
            "Latitude",
            "SN-100",
            purchaseDate);

    private static CreateAssetCommandValidator Validator()
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now);
        return new CreateAssetCommandValidator(clock.Object);
    }
}
