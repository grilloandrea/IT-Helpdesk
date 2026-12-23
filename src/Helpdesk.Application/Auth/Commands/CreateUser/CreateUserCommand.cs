using FluentValidation;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using MediatR;
using ValidationException = Helpdesk.Application.Common.Exceptions.ValidationException;

namespace Helpdesk.Application.Auth.Commands.CreateUser;

public sealed record CreateUserCommand(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department,
    string Role) : IRequest<UserDto>;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("L'email è obbligatoria.")
            .MaximumLength(256).WithMessage("L'email non può superare 256 caratteri.")
            .EmailAddress().WithMessage("L'email non è valida.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("La password è obbligatoria.")
            .MinimumLength(8).WithMessage("La password deve contenere almeno 8 caratteri.");

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("Il nome è obbligatorio.")
            .MaximumLength(100);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Il cognome è obbligatorio.")
            .MaximumLength(100);

        RuleFor(x => x.Department)
            .NotEmpty().WithMessage("Il reparto è obbligatorio.")
            .MaximumLength(100);

        RuleFor(x => x.Role)
            .NotEmpty().WithMessage("Il ruolo è obbligatorio.")
            .Must(role => role is not null && Roles.All.Contains(role))
            .WithMessage($"Il ruolo deve essere uno tra: {string.Join(", ", Roles.All)}.");
    }
}

public sealed class CreateUserCommandHandler(
    IIdentityService identityService,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(Roles.Admin))
        {
            throw new ForbiddenAccessException("Solo un Admin può creare utenti.");
        }

        if (request.Role is null || !Roles.All.Contains(request.Role))
        {
            throw new ValidationException(
            [
                new FluentValidation.Results.ValidationFailure(
                    nameof(CreateUserCommand.Role),
                    $"Il ruolo deve essere uno tra: {string.Join(", ", Roles.All)}.")
            ]);
        }

        var result = await identityService.CreateUserAsync(
            new CreateUserRequest(
                request.Email,
                request.Password,
                request.FirstName,
                request.LastName,
                request.Department,
                request.Role),
            cancellationToken);

        if (!result.Succeeded || result.User is null)
        {
            throw new ValidationException(
                result.Errors.Select(error => new FluentValidation.Results.ValidationFailure("UserCreation", error)));
        }

        return UserDto.From(result.User);
    }
}
