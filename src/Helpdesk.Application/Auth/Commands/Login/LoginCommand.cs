using FluentValidation;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Interfaces;
using MediatR;

namespace Helpdesk.Application.Auth.Commands.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponseDto>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().WithMessage("Inserisci un'email valida.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Inserisci la password.");
    }
}

public sealed class LoginCommandHandler(IIdentityService identityService)
    : IRequestHandler<LoginCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var result = await identityService.LoginAsync(request.Email, request.Password, cancellationToken);

        if (!result.Succeeded
            || result.User is null
            || result.Token is null
            || result.ExpiresAtUtc is null
            || result.RefreshToken is null
            || result.RefreshTokenExpiresAtUtc is null)
        {
            throw new UnauthorizedAccessException("Email o password non corretti.");
        }

        return new AuthResponseDto(
            result.Token,
            result.ExpiresAtUtc.Value,
            result.RefreshToken,
            result.RefreshTokenExpiresAtUtc.Value,
            UserDto.From(result.User));
    }
}
