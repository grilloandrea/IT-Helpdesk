using FluentValidation;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Interfaces;
using MediatR;

namespace Helpdesk.Application.Auth.Commands.RefreshToken;

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResponseDto>;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Il refresh token è obbligatorio.");
    }
}

public sealed class RefreshTokenCommandHandler(IIdentityService identityService)
    : IRequestHandler<RefreshTokenCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var result = await identityService.RefreshAsync(request.RefreshToken, cancellationToken);

        if (!result.Succeeded
            || result.Token is null
            || result.ExpiresAtUtc is null
            || result.RefreshToken is null
            || result.RefreshTokenExpiresAtUtc is null
            || result.User is null)
        {
            throw new UnauthorizedAccessException("Refresh token non valido o scaduto.");
        }

        return new AuthResponseDto(
            result.Token,
            result.ExpiresAtUtc.Value,
            result.RefreshToken,
            result.RefreshTokenExpiresAtUtc.Value,
            UserDto.From(result.User));
    }
}
