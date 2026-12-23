using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using MediatR;

namespace Helpdesk.Application.Assets.Queries.GetAssetAssignees;

public sealed record GetAssetAssigneesQuery : IRequest<IReadOnlyList<AssetAssigneeDto>>;

public sealed class GetAssetAssigneesQueryHandler(
    IIdentityService identityService,
    ICurrentUserService currentUser)
    : IRequestHandler<GetAssetAssigneesQuery, IReadOnlyList<AssetAssigneeDto>>
{
    public async Task<IReadOnlyList<AssetAssigneeDto>> Handle(
        GetAssetAssigneesQuery request,
        CancellationToken cancellationToken)
    {
        var isAdmin = currentUser.IsInRole(Roles.Admin);
        var isTechnician = currentUser.IsInRole(Roles.Technician);

        if (!isAdmin && !isTechnician)
        {
            throw new ForbiddenAccessException(
                "Solo Admin e Tecnici possono consultare gli assegnatari degli asset.");
        }

        var users = await identityService.GetUsersAsync(cancellationToken);

        return users
            .OrderBy(user => user.LastName)
            .ThenBy(user => user.FirstName)
            .Select(user => new AssetAssigneeDto(user.Id, user.FullName, user.Email))
            .ToList();
    }
}
