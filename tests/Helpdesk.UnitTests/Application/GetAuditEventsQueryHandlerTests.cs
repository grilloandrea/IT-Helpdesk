using Helpdesk.Application.Audit.Queries.GetAuditEvents;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class GetAuditEventsQueryHandlerTests
{
    [Fact]
    public async Task Handle_NonAdmin_ThrowsForbidden()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns(Guid.NewGuid());
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(false);

        var handler = new GetAuditEventsQueryHandler(new Mock<IApplicationDbContext>().Object, currentUser.Object);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetAuditEventsQuery(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Handle_Unauthenticated_ThrowsForbidden()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(user => user.UserId).Returns((Guid?)null);
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(false);

        var handler = new GetAuditEventsQueryHandler(new Mock<IApplicationDbContext>().Object, currentUser.Object);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetAuditEventsQuery(),
            CancellationToken.None));
    }
}
