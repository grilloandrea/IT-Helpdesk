using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Commands.UnassignAsset;

public sealed record UnassignAssetCommand(Guid AssetId) : IRequest<Unit>;

public sealed class UnassignAssetCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UnassignAssetCommand, Unit>
{
    public async Task<Unit> Handle(UnassignAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.Assets
            .FirstOrDefaultAsync(a => a.Id == request.AssetId, cancellationToken)
            ?? throw new NotFoundException("Asset non trovato.");

        asset.Unassign();
        await dbContext.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
