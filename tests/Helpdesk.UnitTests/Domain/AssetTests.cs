using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.UnitTests.Domain;

public class AssetTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static Asset NewLaptop()
        => Asset.Create("LAP-100", "Dell Latitude", AssetCategory.Laptop, "Dell", "Latitude", "SN-100", null, Now);

    [Fact]
    public void Create_ShouldBeAvailableAndUppercaseTag()
    {
        var asset = Asset.Create("lap-100", "Dell Latitude", AssetCategory.Laptop, "Dell", "Latitude", "SN-100", null, Now);

        Assert.Equal("LAP-100", asset.AssetTag);
        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
    }

    [Fact]
    public void Create_ShouldTrimValuesAndNormalizeBlankOptionalFieldsToNull()
    {
        var asset = Asset.Create(
            "  lap-200  ",
            "  Dell Latitude  ",
            AssetCategory.Laptop,
            "   ",
            string.Empty,
            " \t ",
            null,
            Now);

        Assert.Equal("LAP-200", asset.AssetTag);
        Assert.Equal("Dell Latitude", asset.Name);
        Assert.Null(asset.Manufacturer);
        Assert.Null(asset.Model);
        Assert.Null(asset.SerialNumber);
        Assert.Null(asset.PurchaseDate);
    }

    [Fact]
    public void Create_ShouldTrimNonBlankOptionalFields()
    {
        var purchaseDate = new DateOnly(2025, 12, 31);
        var asset = Asset.Create(
            "lap-201",
            "Dell Latitude",
            AssetCategory.Laptop,
            "  Dell  ",
            "  Latitude  ",
            "  SN-201  ",
            purchaseDate,
            Now);

        Assert.Equal("Dell", asset.Manufacturer);
        Assert.Equal("Latitude", asset.Model);
        Assert.Equal("SN-201", asset.SerialNumber);
        Assert.Equal(purchaseDate, asset.PurchaseDate);
    }

    [Fact]
    public void AssignTo_ShouldSetStatusAndAssignmentDate()
    {
        var asset = NewLaptop();
        var userId = Guid.NewGuid();

        asset.AssignTo(userId, Now.AddDays(1));

        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(userId, asset.AssignedToUserId);
        Assert.Equal(Now.AddDays(1), asset.AssignedAtUtc);
    }

    [Fact]
    public void MarkUnderRepair_ShouldClearAssignment()
    {
        var asset = NewLaptop();
        asset.AssignTo(Guid.NewGuid(), Now.AddDays(1));

        asset.MarkUnderRepair();

        Assert.Equal(AssetStatus.UnderRepair, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(asset.AssignedAtUtc);
    }

    [Fact]
    public void RetiredAsset_CannotBeAssigned()
    {
        var asset = NewLaptop();
        asset.Retire();

        Assert.Throws<DomainException>(() => asset.AssignTo(Guid.NewGuid(), Now.AddDays(1)));
    }
}
