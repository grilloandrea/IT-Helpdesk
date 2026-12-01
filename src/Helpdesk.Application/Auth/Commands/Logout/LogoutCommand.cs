using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;

namespace Helpdesk.Application.Auth.Commands.Logout;

public sealed record LogoutCommand(string RefreshToken) : IRequest<Unit>;

public sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Il refresh token è obbligatorio.");
    }
}

public sealed class LogoutCommandHandler(
    IIdentityService identityService,
    IApplicationDbContext dbContext,
    IDateTimeProvider clock)
    : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var result = await identityService.LogoutAsync(request.RefreshToken, cancellationToken);

        if (result.Revoked
            && result.UserId is { } userId
            && result.RefreshTokenId is { } refreshTokenId)
        {
            AuditTrail.Record(
                dbContext,
                clock.UtcNow,
                userId,
                null,
                AuditAction.RefreshTokenRevoked,
                AuditResourceType.RefreshToken,
                refreshTokenId,
                AuditMetadata.Create(new Dictionary<string, string?>
                {
                    ["reason"] = "logout"
                }));

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return Unit.Value;
    }
}
