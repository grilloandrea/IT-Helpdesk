using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Commands.UnassignAsset;

public sealed record UnassignAssetCommand(Guid AssetId) : IRequest<Unit>;

public sealed class UnassignAssetCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<UnassignAssetCommand, Unit>
{
    public async Task<Unit> Handle(UnassignAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.Assets
            .FirstOrDefaultAsync(a => a.Id == request.AssetId, cancellationToken)
            ?? throw new NotFoundException("Asset non trovato.");

        var now = clock.UtcNow;
        var previousAssignedToUserId = asset.AssignedToUserId;
        var previousStatus = asset.Status;
        asset.Unassign();

        if (previousAssignedToUserId is not null || previousStatus != asset.Status)
        {
            AuditTrail.Record(
                dbContext,
                now,
                currentUser,
                AuditAction.AssetUnassigned,
                AuditResourceType.Asset,
                asset.Id,
                AuditMetadata.Create(new Dictionary<string, string?>
                {
                    ["previousAssignedToUserId"] = previousAssignedToUserId?.ToString(),
                    ["fromStatus"] = previousStatus.ToString(),
                    ["toStatus"] = asset.Status.ToString()
                }));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
