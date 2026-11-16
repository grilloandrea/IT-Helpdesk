using Helpdesk.Domain.Enums;

namespace Helpdesk.Application.Assets.Dtos;

public sealed record AssetDto(
    Guid Id,
    string AssetTag,
    string Name,
    AssetCategory Category,
    AssetStatus Status,
    string? Manufacturer,
    string? Model,
    string? SerialNumber,
    DateOnly? PurchaseDate,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTimeOffset? AssignedAtUtc,
    DateTimeOffset CreatedAtUtc);
