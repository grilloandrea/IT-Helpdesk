namespace Helpdesk.Web.Models;

/// <summary>
/// Client-side mirror of the API asset status contract. Numeric values match
/// the server enum because the API serializes enums as numbers.
/// </summary>
public enum AssetStatus
{
    Available = 0,
    Assigned = 1,
    UnderRepair = 2,
    Retired = 3
}

/// <summary>
/// Client-side mirror of the API asset category contract.
/// </summary>
public enum AssetCategory
{
    Laptop = 0,
    Desktop = 1,
    Monitor = 2,
    Phone = 3,
    Peripheral = 4,
    Other = 5
}

public sealed record AssetRecord(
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

public sealed record CreateAssetRequest(
    string AssetTag,
    string Name,
    AssetCategory Category,
    string? Manufacturer,
    string? Model,
    string? SerialNumber,
    DateOnly? PurchaseDate);

public sealed record AssetAssignee(Guid Id, string FullName, string Email);

public sealed record AssignAssetRequest(Guid UserId);

public sealed record UpdateAssetStatusRequest(AssetStatus Status);
