using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Queries.GetAssets;

public sealed record GetAssetsQuery(
    AssetStatus? Status = null,
    AssetCategory? Category = null,
    bool? AssignedToMe = null,
    string? Search = null) : IRequest<IReadOnlyList<AssetDto>>;

public sealed class GetAssetsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IUserDirectory userDirectory)
    : IRequestHandler<GetAssetsQuery, IReadOnlyList<AssetDto>>
{
    public async Task<IReadOnlyList<AssetDto>> Handle(GetAssetsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per consultare gli asset.");

        var query = dbContext.Assets.AsNoTracking();

        if (currentUser.IsInRole(Roles.EndUser))
        {
            query = query.Where(a => a.AssignedToUserId == userId);
        }

        if (request.AssignedToMe is true)
        {
            query = query.Where(a => a.AssignedToUserId == userId);
        }

        if (request.Status is { } status)
        {
            query = query.Where(a => a.Status == status);
        }

        if (request.Category is { } category)
        {
            query = query.Where(a => a.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.Name.ToLower().Contains(term) ||
                a.AssetTag.ToLower().Contains(term) ||
                (a.SerialNumber != null && a.SerialNumber.ToLower().Contains(term)));
        }

        var assets = await query
            .OrderBy(a => a.AssetTag)
            .Take(500)
            .ToListAsync(cancellationToken);

        var ids = assets
            .Where(a => a.AssignedToUserId.HasValue)
            .Select(a => a.AssignedToUserId!.Value)
            .Distinct()
            .ToList();

        IReadOnlyList<UserInfo> users = await userDirectory.GetByIdsAsync(ids, cancellationToken);

        return assets.Select(a => AssetMapping.ToDto(a, users.ToDictionary(u => u.Id))).ToList();
    }
}
