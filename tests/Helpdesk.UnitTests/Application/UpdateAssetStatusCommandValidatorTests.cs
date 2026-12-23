using Helpdesk.Application.Assets.Commands.UpdateAssetStatus;
using Helpdesk.Domain.Enums;

namespace Helpdesk.UnitTests.Application;

public class UpdateAssetStatusCommandValidatorTests
{
    private readonly UpdateAssetStatusCommandValidator _validator = new();

    [Theory]
    [InlineData(AssetStatus.Available)]
    [InlineData(AssetStatus.UnderRepair)]
    [InlineData(AssetStatus.Retired)]
    public void Validate_SupportedStatus_IsValid(AssetStatus status)
    {
        var result = _validator.Validate(new UpdateAssetStatusCommand(Guid.NewGuid(), status));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_AssignedStatus_IsInvalid()
    {
        var result = _validator.Validate(new UpdateAssetStatusCommand(Guid.NewGuid(), AssetStatus.Assigned));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateAssetStatusCommand.Status), error.PropertyName);
        Assert.Contains("endpoint di assegnazione", error.ErrorMessage);
    }

    [Fact]
    public void Validate_UnknownStatus_IsInvalid()
    {
        var result = _validator.Validate(new UpdateAssetStatusCommand(Guid.NewGuid(), (AssetStatus)999));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_EmptyAssetId_IsInvalid()
    {
        var result = _validator.Validate(new UpdateAssetStatusCommand(Guid.Empty, AssetStatus.Available));

        Assert.False(result.IsValid);
    }
}
