using Helpdesk.Application.Assets.Commands.CreateAsset;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class CreateAssetCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_DuplicateAssetTagIgnoringCase_ThrowsWithoutAddingAuditOrSaving()
    {
        var existing = NewAsset("LAP-100", "SN-100");
        var added = (Asset?)null;
        var audit = (AuditEvent?)null;
        var dbContext = CreateDbContext([existing], asset => added = asset, auditEvent => audit = auditEvent);
        var handler = CreateHandler(dbContext);

        var exception = await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            NewCommand(" lap-100 ", "SN-NEW"),
            CancellationToken.None));

        Assert.Equal("Esiste già un asset con questo codice asset.", exception.Message);
        Assert.Null(added);
        Assert.Null(audit);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DuplicateSerialNumber_ThrowsWithoutAddingAuditOrSaving()
    {
        var existing = NewAsset("LAP-100", "SN-100");
        var added = (Asset?)null;
        var audit = (AuditEvent?)null;
        var dbContext = CreateDbContext([existing], asset => added = asset, auditEvent => audit = auditEvent);
        var handler = CreateHandler(dbContext);

        var exception = await Assert.ThrowsAsync<DomainException>(() => handler.Handle(
            NewCommand("LAP-200", "  SN-100  "),
            CancellationToken.None));

        Assert.Equal("Esiste già un asset con questo numero di serie.", exception.Message);
        Assert.Null(added);
        Assert.Null(audit);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BlankSerialNumber_AllowsAssetWhenAnotherAssetHasNoSerial()
    {
        var existing = NewAsset("LAP-100", null);
        var added = (Asset?)null;
        var audit = (AuditEvent?)null;
        var dbContext = CreateDbContext([existing], asset => added = asset, auditEvent => audit = auditEvent);
        var handler = CreateHandler(dbContext);

        var id = await handler.Handle(NewCommand("LAP-200", "   "), CancellationToken.None);

        Assert.NotEqual(Guid.Empty, id);
        Assert.NotNull(added);
        Assert.Equal(id, added.Id);
        Assert.Equal("LAP-200", added.AssetTag);
        Assert.Null(added.SerialNumber);
        Assert.Null(added.Manufacturer);
        Assert.Null(added.Model);
        Assert.NotNull(audit);
        Assert.Equal(AuditAction.AssetCreated, audit.Action);
        Assert.Equal(id, audit.ResourceId);
        Assert.Contains("\"assetTag\":\"LAP-200\"", audit.Metadata);
        dbContext.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        dbContext.Verify(context => context.AuditEvents.Add(It.IsAny<AuditEvent>()), Times.Once);
    }

    private static Asset NewAsset(string assetTag, string? serialNumber)
        => Asset.Create(assetTag, "Asset test", AssetCategory.Laptop, null, null, serialNumber, null, Now);

    private static CreateAssetCommand NewCommand(string assetTag, string? serialNumber)
        => new(
            assetTag,
            "Asset test",
            AssetCategory.Laptop,
            "   ",
            string.Empty,
            serialNumber);

    private static CreateAssetCommandHandler CreateHandler(Mock<IApplicationDbContext> dbContext)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(user => user.Email).Returns("admin@example.com");

        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(provider => provider.UtcNow).Returns(Now);

        return new CreateAssetCommandHandler(dbContext.Object, currentUser.Object, clock.Object);
    }

    private static Mock<IApplicationDbContext> CreateDbContext(
        IEnumerable<Asset> assets,
        Action<Asset> captureAdded,
        Action<AuditEvent> captureAuditEvent)
    {
        var queryable = new TestAsyncEnumerable<Asset>(assets);
        var query = (IQueryable<Asset>)queryable;

        var assetDbSet = new Mock<DbSet<Asset>>();
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.Provider).Returns(query.Provider);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.Expression).Returns(query.Expression);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.ElementType).Returns(query.ElementType);
        assetDbSet.As<IQueryable<Asset>>().Setup(set => set.GetEnumerator()).Returns(() => query.GetEnumerator());
        assetDbSet.Setup(set => set.Add(It.IsAny<Asset>())).Callback(captureAdded);

        var auditDbSet = new Mock<DbSet<AuditEvent>>();
        auditDbSet.Setup(set => set.Add(It.IsAny<AuditEvent>())).Callback(captureAuditEvent);

        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.SetupGet(context => context.Assets).Returns(assetDbSet.Object);
        dbContext.SetupGet(context => context.AuditEvents).Returns(auditDbSet.Object);
        dbContext.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return dbContext;
    }
}
