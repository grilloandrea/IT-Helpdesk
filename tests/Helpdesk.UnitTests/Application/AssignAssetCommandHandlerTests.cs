using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Assets.Commands.AssignAsset;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class AssignAssetCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ValidUser_AssignsAssetAndRecordsAudit()
    {
        var asset = NewAsset();
        var userId = Guid.NewGuid();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var directory = UserDirectory(userId, "utente@example.com");
        var handler = CreateHandler(dbContext, directory.Object);

        await handler.Handle(new AssignAssetCommand(asset.Id, userId), CancellationToken.None);

        Assert.Equal(AssetStatus.Assigned, asset.Status);
        Assert.Equal(userId, asset.AssignedToUserId);
        Assert.Equal(Now.AddHours(1), asset.AssignedAtUtc);
        Assert.NotNull(captured);
        Assert.Equal(AuditAction.AssetAssigned, captured.Action);
        Assert.Equal(asset.Id, captured.ResourceId);
        Assert.Contains(userId.ToString(), captured.Metadata);
        Assert.Contains("\"status\":\"Assigned\"", captured.Metadata);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ReassignToAnotherUser_RecordsPreviousAssignee()
    {
        var asset = NewAsset();
        var previousUserId = Guid.NewGuid();
        var newUserId = Guid.NewGuid();
        asset.AssignTo(previousUserId, Now.AddHours(-1));
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var directory = UserDirectory(newUserId, "nuovo@example.com");
        var handler = CreateHandler(dbContext, directory.Object);

        await handler.Handle(new AssignAssetCommand(asset.Id, newUserId), CancellationToken.None);

        Assert.Equal(newUserId, asset.AssignedToUserId);
        Assert.NotNull(captured);
        Assert.Contains(previousUserId.ToString(), captured.Metadata);
        Assert.Contains(newUserId.ToString(), captured.Metadata);
    }

    [Fact]
    public async Task Handle_UnknownUser_ThrowsWithoutAuditOrSaving()
    {
        var asset = NewAsset();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var directory = new Mock<IUserDirectory>();
        directory
            .Setup(service => service.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserInfo?)null);
        var handler = CreateHandler(dbContext, directory.Object);

        var exception = await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignAssetCommand(asset.Id, Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("Il dipendente selezionato non esiste.", exception.Message);
        Assert.Equal(AssetStatus.Available, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(captured);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_RetiredAsset_ThrowsWithoutAuditOrSaving()
    {
        var asset = NewAsset();
        asset.Retire();
        var userId = Guid.NewGuid();
        var captured = (AuditEvent?)null;
        var dbContext = CreateDbContext([asset], auditEvent => captured = auditEvent);
        var directory = UserDirectory(userId, "utente@example.com");
        var handler = CreateHandler(dbContext, directory.Object);

        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            new AssignAssetCommand(asset.Id, userId),
            CancellationToken.None));

        Assert.Equal(AssetStatus.Retired, asset.Status);
        Assert.Null(asset.AssignedToUserId);
        Assert.Null(captured);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Asset NewAsset()
        => Asset.Create("LAP-100", "Dell Latitude", AssetCategory.Laptop, "Dell", "Latitude", "SN-100", null, Now);

    private static Mock<IUserDirectory> UserDirectory(Guid userId, string email)
    {
        var directory = new Mock<IUserDirectory>();
        directory
            .Setup(service => service.FindByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserInfo(userId, email, "Mario", "Rossi", "QA", ["UtenteBase"]));
        return directory;
    }

    private static AssignAssetCommandHandler CreateHandler(
        Mock<IApplicationDbContext> dbContext,
        IUserDirectory userDirectory)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(user => user.Email).Returns("tecnico@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now.AddHours(1));

        return new AssignAssetCommandHandler(dbContext.Object, currentUser.Object, userDirectory, clock.Object);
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
