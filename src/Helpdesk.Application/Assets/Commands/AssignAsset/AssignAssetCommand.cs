using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Commands.AssignAsset;

public sealed record AssignAssetCommand(Guid AssetId, Guid UserId) : IRequest<Unit>;

public sealed class AssignAssetCommandValidator : AbstractValidator<AssignAssetCommand>
{
    public AssignAssetCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Seleziona un dipendente.");
    }
}

public sealed class AssignAssetCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory,
    IDateTimeProvider clock)
    : IRequestHandler<AssignAssetCommand, Unit>
{
    public async Task<Unit> Handle(AssignAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.Assets
            .FirstOrDefaultAsync(a => a.Id == request.AssetId, cancellationToken)
            ?? throw new NotFoundException("Asset non trovato.");

        var user = await userDirectory.FindByIdAsync(request.UserId, cancellationToken)
            ?? throw new DomainException("Il dipendente selezionato non esiste.");

        var now = clock.UtcNow;
        var previousAssignedToUserId = asset.AssignedToUserId;
        asset.AssignTo(user.Id, now);

        AuditTrail.Record(
            dbContext,
            now,
            currentUser,
            AuditAction.AssetAssigned,
            AuditResourceType.Asset,
            asset.Id,
            AuditMetadata.Create(new Dictionary<string, string?>
            {
                ["assignedToUserId"] = user.Id.ToString(),
                ["previousAssignedToUserId"] = previousAssignedToUserId?.ToString(),
                ["status"] = asset.Status.ToString()
            }));

        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
