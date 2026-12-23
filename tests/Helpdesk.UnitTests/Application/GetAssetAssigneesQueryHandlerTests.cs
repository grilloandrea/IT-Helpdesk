using Helpdesk.Application.Assets.Queries.GetAssetAssignees;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using Moq;

namespace Helpdesk.UnitTests.Application;

public class GetAssetAssigneesQueryHandlerTests
{
    [Fact]
    public async Task Handle_NonAdminOrTechnician_ThrowsForbidden()
    {
        var identityService = new Mock<IIdentityService>();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(false);
        currentUser.Setup(user => user.IsInRole(Roles.Technician)).Returns(false);

        var handler = new GetAssetAssigneesQueryHandler(identityService.Object, currentUser.Object);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetAssetAssigneesQuery(),
            CancellationToken.None));

        identityService.Verify(
            service => service.GetUsersAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_Technician_ReturnsAllUsersForSelection()
    {
        var users = new List<UserInfo>
        {
            new(
                Guid.NewGuid(),
                "utente@helpdesk.local",
                "Luca",
                "Utente",
                "Operations",
                [Roles.EndUser]),
            new(
                Guid.NewGuid(),
                "admin@helpdesk.local",
                "Anna",
                "Admin",
                "IT",
                [Roles.Admin])
        };

        var identityService = new Mock<IIdentityService>();
        identityService
            .Setup(service => service.GetUsersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(false);
        currentUser.Setup(user => user.IsInRole(Roles.Technician)).Returns(true);

        var handler = new GetAssetAssigneesQueryHandler(identityService.Object, currentUser.Object);

        var result = await handler.Handle(new GetAssetAssigneesQuery(), CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal("Anna Admin", result[0].FullName);
        Assert.Equal("admin@helpdesk.local", result[0].Email);
        Assert.Equal("Luca Utente", result[1].FullName);
        Assert.Equal("utente@helpdesk.local", result[1].Email);
        Assert.Equal(users[1].Id, result[0].Id);
        Assert.Equal(users[0].Id, result[1].Id);
    }
}
