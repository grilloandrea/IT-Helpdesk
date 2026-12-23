using Helpdesk.Application.Assets.Commands.UpdateAssetStatus;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class UpdateAssetStatusCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ChangedStatus_RecordsAudit()
    {
        var asset = NewAsset();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await handler.Handle(
            new UpdateAssetStatusCommand(asset.Id, AssetStatus.UnderRepair),
            CancellationToken.None);

        Assert.Equal(AssetStatus.UnderRepair, asset.Status);
        Assert.NotNull(captured);
        Assert.Equal(AuditAction.AssetStatusChanged, captured.Action);
        Assert.Contains("\"fromStatus\":\"Available\"", captured.Metadata);
        Assert.Contains("\"toStatus\":\"UnderRepair\"", captured.Metadata);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_SameStatus_DoesNotRecordAudit()
    {
        var asset = NewAsset();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await handler.Handle(
            new UpdateAssetStatusCommand(asset.Id, AssetStatus.Available),
            CancellationToken.None);

        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(captured);
    }

    [Fact]
    public async Task Handle_RetiredAssetToUnderRepair_ThrowsWithoutAuditOrSaving()
    {
        var asset = NewAsset();
        asset.Retire();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UpdateAssetStatusCommand(asset.Id, AssetStatus.UnderRepair),
            CancellationToken.None));

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(captured);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_RetiredAssetToAvailable_ThrowsWithoutAuditOrSaving()
    {
        var asset = NewAsset();
        asset.Retire();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UpdateAssetStatusCommand(asset.Id, AssetStatus.Available),
            CancellationToken.None));

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(captured);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_AssignedStatusDirectly_ThrowsWithoutAuditOrSaving()
    {
        var asset = NewAsset();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var handler = CreateHandler(dbContext);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new UpdateAssetStatusCommand(asset.Id, AssetStatus.Assigned),
            CancellationToken.None));

        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(captured);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Asset NewAsset()
        => Asset.Create("LAP-100", "Dell Latitude", AssetCategory.Laptop, "Dell", "Latitude", "SN-100", null, Now);

    private static UpdateAssetStatusCommandHandler CreateHandler(Mock<IApplicationDbContext> dbContext)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(user => user.Email).Returns("tecnico@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now.AddHours(1));

        return new UpdateAssetStatusCommandHandler(dbContext.Object, currentUser.Object, clock.Object);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        IEnumerable<Asset> assets,
        Action<AuditEvent> captureAuditEvent)
    {
        var query = (IQueryable<Asset>)new TestAsyncEnumerable<Asset>(assets);

        var assetDbSet = new Mock<DbSet<Asset>>();
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.Provider).Returns(query.Provider);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.Expression).Returns(query.Expression);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.ElementType).Returns(query.ElementType);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());

        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        auditDbSet.Setup(set => set.Add(It.IsAny<AuditEvent>())).Callback(captureAuditEvent);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Assets).Returns(assetDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return dbContext;
    }
}
