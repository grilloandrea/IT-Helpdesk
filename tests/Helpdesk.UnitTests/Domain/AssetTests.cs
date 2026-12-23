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
    public void AssignTo_UnderRepairAsset_ShouldAssign()
    {
        var asset = NewLaptop();
        asset.MarkUnderRepair();
        var userId = Guid.NewGuid();

        asset.AssignTo(userId, Now.AddDays(1));

        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(userId, asset.AssignedToUserId);
        Assert.Equal(Now.AddDays(1), asset.AssignedAtUtc);
    }

    [Fact]
    public void AssignTo_AlreadyAssignedAsset_ShouldReassign()
    {
        var asset = NewLaptop();
        asset.AssignTo(Guid.NewGuid(), Now.AddDays(1));
        var newUserId = Guid.NewGuid();

        asset.AssignTo(newUserId, Now.AddDays(2));

        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(newUserId, asset.AssignedToUserId);
        Assert.Equal(Now.AddDays(2), asset.AssignedAtUtc);
    }

    [Fact]
    public void AssignTo_EmptyUser_ShouldThrowWithoutChanges()
    {
        var asset = NewLaptop();

        Assert.Throws<DomainException>(() => asset.AssignTo(Guid.Empty, Now.AddDays(1)));

        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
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
    public void MarkAvailable_FromAssignedAndUnderRepair_ShouldClearAssignment()
    {
        var assigned = NewLaptop();
        assigned.AssignTo(Guid.NewGuid(), Now.AddDays(1));

        assigned.MarkAvailable();
        Assert.Equal(AssetStatus.Available, assigned.Status);
        Assert.Null(assigned.AssignedToUserId);
        Assert.Null(assigned.AssignedAtUtc);

        var underRepair = NewLaptop();
        underRepair.MarkUnderRepair();

        underRepair.MarkAvailable();
        Assert.Equal(AssetStatus.Available, underRepair.Status);
    }

    [Fact]
    public void Unassign_AssignedAsset_ShouldReturnAvailableAndClearAssignment()
    {
        var asset = NewLaptop();
        asset.AssignTo(Guid.NewGuid(), Now.AddDays(1));

        asset.Unassign();

        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(asset.AssignedAtUtc);
    }

    [Fact]
    public void Unassign_AvailableAsset_ShouldBeNoOp()
    {
        var asset = NewLaptop();

        asset.Unassign();

        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(asset.AssignedAtUtc);
    }

    [Fact]
    public void Retire_AssignedAsset_ShouldClearAssignment()
    {
        var asset = NewLaptop();
        asset.AssignTo(Guid.NewGuid(), Now.AddDays(1));

        asset.Retire();

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(asset.AssignedAtUtc);
    }

    [Fact]
    public void Retire_AlreadyRetired_ShouldBeNoOp()
    {
        var asset = NewLaptop();
        asset.Retire();
        asset.Retire();

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(asset.AssignedToUserId);
    }

    [Fact]
    public void RetiredAsset_CannotBeAssigned()
    {
        var asset = NewLaptop();
        asset.Retire();

        Assert.Throws<DomainException>(() => asset.AssignTo(Guid.NewGuid(), Now.AddDays(1)));
        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(asset.AssignedToUserId);
    }

    [Fact]
    public void RetiredAsset_CannotBeMarkedUnderRepairOrAvailable()
    {
        var asset = NewLaptop();
        asset.Retire();

        Assert.Throws<DomainException>(asset.MarkUnderRepair);
        Assert.Throws<DomainException>(asset.MarkAvailable);
        Assert.Equal(AssetStatus.Retired, asset.Status);
    }

    [Fact]
    public void RetiredAsset_Unassign_ShouldBeNoOp()
    {
        var asset = NewLaptop();
        asset.Retire();

        asset.Unassign();

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(asset.AssignedToUserId);
    }
}
