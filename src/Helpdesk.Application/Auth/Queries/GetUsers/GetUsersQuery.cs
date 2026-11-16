using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using MediatR;

namespace Helpdesk.Application.Auth.Queries.GetUsers;

public sealed record GetUsersQuery(string? Role = null) : IRequest<IReadOnlyList<UserDto>>;

public sealed class GetUsersQueryHandler(
    IIdentityService identityService,
    ICurrentUserService currentUser)
    : IRequestHandler<GetUsersQuery, IReadOnlyList<UserDto>>
{
    public async Task<IReadOnlyList<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var isAdmin = currentUser.IsInRole(Roles.Admin);
        var isTechnician = currentUser.IsInRole(Roles.Technician);

        if (!isAdmin && !isTechnician)
        {
            throw new ForbiddenAccessException("Solo Admin e Tecnici possono consultare l'elenco utenti.");
        }

        var users = await identityService.GetUsersAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            users = users.Where(u => u.Roles.Contains(request.Role)).ToList();
        }
        else if (!isAdmin)
        {
            // A technician only needs the list of technicians (for assignment).
            users = users.Where(u => u.Roles.Contains(Roles.Technician)).ToList();
        }

        return users
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .Select(UserDto.From)
            .ToList();
    }
}
