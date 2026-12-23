using FluentValidation;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using MediatR;
using ValidationException = Helpdesk.Application.Common.Exceptions.ValidationException;

namespace Helpdesk.Application.Auth.Commands.RegisterUser;

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Department,
    string? Role = null) : IRequest<AuthResponseDto>;

public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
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
            .Must(role => role is null || Roles.All.Contains(role))
            .WithMessage($"Il ruolo deve essere uno tra: {string.Join(", ", Roles.All)}.");
    }
}

public sealed class RegisterUserCommandHandler(
    IIdentityService identityService,
    ICurrentUserService currentUser)
    : IRequestHandler<RegisterUserCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        var role = string.IsNullOrWhiteSpace(request.Role) ? Roles.EndUser : request.Role;

        // Public registration can only create basic users. Elevated roles are
        // reserved to an authenticated Admin.
        if (role != Roles.EndUser && !currentUser.IsInRole(Roles.Admin))
        {
            throw new ForbiddenAccessException("Solo un Admin può creare utenti con ruolo Tecnico o Admin.");
        }

        var result = await identityService.RegisterAsync(
            new RegisterUserRequest(
                request.Email,
                request.Password,
                request.FirstName,
                request.LastName,
                request.Department,
                role),
            cancellationToken);

        if (!result.Succeeded
            || result.User is null
            || result.Token is null
            || result.ExpiresAtUtc is null
            || result.RefreshToken is null
            || result.RefreshTokenExpiresAtUtc is null)
        {
            throw new ValidationException(
                result.Errors.Select(error => new FluentValidation.Results.ValidationFailure("Registration", error)));
        }

        return new AuthResponseDto(
            result.Token,
            result.ExpiresAtUtc.Value,
            result.RefreshToken,
            result.RefreshTokenExpiresAtUtc.Value,
            UserDto.From(result.User));
    }
}
