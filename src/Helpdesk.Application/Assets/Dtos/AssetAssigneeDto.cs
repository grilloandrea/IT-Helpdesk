namespace Helpdesk.Application.Assets.Dtos;

public sealed record AssetAssigneeDto(
    Guid Id,
    string FullName,
    string Email);
