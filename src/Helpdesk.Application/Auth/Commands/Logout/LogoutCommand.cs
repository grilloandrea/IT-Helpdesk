using FluentValidation;
using Helpdesk.Application.Common.Interfaces;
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

public sealed class LogoutCommandHandler(IIdentityService identityService)
    : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await identityService.LogoutAsync(request.RefreshToken, cancellationToken);
        return Unit.Value;
    }
}
