using Helpdesk.Application.Assets.Dtos;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Entities;

namespace Helpdesk.Application.Assets;

public static class AssetMapping
{
    public static AssetDto ToDto(Asset asset, IReadOnlyDictionary<Guid, UserInfo> users)
        => new(
            asset.Id,
            asset.AssetTag,
            asset.Name,
            asset.Category,
            asset.Status,
            asset.Manufacturer,
            asset.Model,
            asset.SerialNumber,
            asset.PurchaseDate,
            asset.AssignedToUserId,
            asset.AssignedToUserId is { } assignee && users.TryGetValue(assignee, out var user)
                ? user.FullName
                : null,
            asset.AssignedAtUtc,
            asset.CreatedAtUtc);
}
