using Helpdesk.Application.Auth.Commands.CreateUser;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using Moq;
using ValidationException = Helpdesk.Application.Common.Exceptions.ValidationException;

namespace Helpdesk.UnitTests.Application;

public class CreateUserCommandHandlerTests
{
    [Theory]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.EndUser)]
    public async Task Handle_NonAdmin_ThrowsForbiddenWithoutCreatingUser(string creatorRole)
    {
        var identityService = new Mock<IIdentityService>();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(false);
        currentUser.Setup(user => user.IsInRole(creatorRole)).Returns(true);
        var handler = new CreateUserCommandHandler(identityService.Object, currentUser.Object);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            NewCommand(Roles.EndUser),
            CancellationToken.None));

        identityService.Verify(
            service => service.CreateUserAsync(It.IsAny<CreateUserRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
        identityService.Verify(
            service => service.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(Roles.EndUser)]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.Admin)]
    public async Task Handle_Admin_CreatesRequestedRoleAndReturnsUserWithoutTokens(string role)
    {
        var userId = Guid.NewGuid();
        var createdUser = new UserInfo(
            userId,
            "nuovo.utente@example.com",
            "Nuovo",
            "Utente",
            "QA",
            [role]);
        var identityService = new Mock<IIdentityService>();
        identityService
            .Setup(service => service.CreateUserAsync(
                It.Is<CreateUserRequest>(request =>
                    request.Email == "nuovo.utente@example.com"
                    && request.Password == "Integration123!"
                    && request.FirstName == "Nuovo"
                    && request.LastName == "Utente"
                    && request.Department == "QA"
                    && request.Role == role),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateUserResult.Success(createdUser));
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(true);
        var handler = new CreateUserCommandHandler(identityService.Object, currentUser.Object);

        var result = await handler.Handle(NewCommand(role), CancellationToken.None);

        Assert.Equal(userId, result.Id);
        Assert.Equal("nuovo.utente@example.com", result.Email);
        Assert.Equal("Nuovo", result.FirstName);
        Assert.Equal("Utente", result.LastName);
        Assert.Equal("QA", result.Department);
        Assert.Equal([role], result.Roles);
        identityService.Verify(
            service => service.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_DuplicateEmail_ThrowsValidationExceptionWithoutUser()
    {
        var identityService = new Mock<IIdentityService>();
        identityService
            .Setup(service => service.CreateUserAsync(It.IsAny<CreateUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateUserResult.Failure("Esiste già un utente con questa email."));
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(true);
        var handler = new CreateUserCommandHandler(identityService.Object, currentUser.Object);

        var exception = await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            NewCommand(Roles.Technician),
            CancellationToken.None));

        Assert.Equal(
            ["Esiste già un utente con questa email."],
            exception.Errors["UserCreation"]);
    }

    [Fact]
    public async Task Handle_UnknownRole_ThrowsValidationExceptionWithoutCallingIdentityService()
    {
        var identityService = new Mock<IIdentityService>();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.IsInRole(Roles.Admin)).Returns(true);
        var handler = new CreateUserCommandHandler(identityService.Object, currentUser.Object);

        var exception = await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            NewCommand("SuperAdmin"),
            CancellationToken.None));

        Assert.Contains(nameof(CreateUserCommand.Role), exception.Errors.Keys);
        identityService.Verify(
            service => service.CreateUserAsync(It.IsAny<CreateUserRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static CreateUserCommand NewCommand(string role)
        => new(
            "nuovo.utente@example.com",
            "Integration123!",
            "Nuovo",
            "Utente",
            "QA",
            role);
}
