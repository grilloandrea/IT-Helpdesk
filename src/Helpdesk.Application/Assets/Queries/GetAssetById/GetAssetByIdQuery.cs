using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Queries.GetAssetById;

public sealed record GetAssetByIdQuery(Guid Id) : IRequest<AssetDto>;

public sealed class GetAssetByIdQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory)
    : IRequestHandler<GetAssetByIdQuery, AssetDto>
{
    public async Task<AssetDto> Handle(GetAssetByIdQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per consultare l'asset.");

        var asset = await dbContext.Assets
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Asset non trovato.");

        if (currentUser.IsInRole(Roles.EndUser) && asset.AssignedToUserId != userId)
        {
            throw new ForbiddenAccessException("Puoi vedere solo gli asset a te assegnati.");
        }

        IReadOnlyList<UserInfo> users = asset.AssignedToUserId is { } assignee
            ? await userDirectory.GetByIdsAsync([assignee], cancellationToken)
            : [];

        return AssetMapping.ToDto(asset, users.ToDictionary(u => u.Id));
    }
}
