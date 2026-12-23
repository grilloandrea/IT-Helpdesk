using FluentValidation;
using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;

namespace Helpdesk.Application.Auth.Commands.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponseDto>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Inserisci un'email valida.")
            .MaximumLength(256).WithMessage("L'email non può superare 256 caratteri.")
            .EmailAddress().WithMessage("Inserisci un'email valida.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Inserisci la password.");
    }
}

public sealed class LoginCommandHandler(
    IIdentityService identityService,
    IApplicationDbContext dbContext,
    IDateTimeProvider clock)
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
            var failedUserId = await identityService.FindUserIdByEmailAsync(request.Email, cancellationToken);

            AuditTrail.Record(
                dbContext,
                clock.UtcNow,
                failedUserId,
                request.Email.Trim(),
                AuditAction.LoginFailed,
                failedUserId is null ? AuditResourceType.Authentication : AuditResourceType.User,
                failedUserId,
                AuditMetadata.Create(new Dictionary<string, string?>
                {
                    ["reason"] = "invalid_credentials"
                }));

            await dbContext.SaveChangesAsync(cancellationToken);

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
