using Helpdesk.Application.Auth.Dtos;
using Helpdesk.Application.Common.Interfaces;
using MediatR;

namespace Helpdesk.Application.Auth.Queries.GetCurrentUser;

public sealed record GetCurrentUserQuery : IRequest<UserDto?>;

public sealed class GetCurrentUserQueryHandler(
    IIdentityService identityService,
    ICurrentUserService currentUser)
    : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    public async Task<UserDto?> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return null;
        }

        var user = await identityService.GetUserAsync(userId, cancellationToken);
        return user is null ? null : UserDto.From(user);
    }
}
