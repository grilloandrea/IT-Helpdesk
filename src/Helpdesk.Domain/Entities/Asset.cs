using Helpdesk.Domain.Common;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.Domain.Entities;

public class Asset : Entity
{
    public string AssetTag { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public AssetCategory Category { get; private set; }
    public AssetStatus Status { get; private set; }

    public string? Manufacturer { get; private set; }
    public string? Model { get; private set; }
    public string? SerialNumber { get; private set; }

    public DateOnly? PurchaseDate { get; private set; }

    public Guid? AssignedToUserId { get; private set; }
    public DateTimeOffset? AssignedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    private Asset()
    {
        // Required by EF Core.
    }

    private Asset(
        string assetTag,
        string name,
        AssetCategory category,
        string? manufacturer,
        string? model,
        string? serialNumber,
        DateOnly? purchaseDate,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(assetTag))
        {
            throw new DomainException("Il codice asset (asset tag) è obbligatorio.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Il nome dell'asset è obbligatorio.");
        }

        AssetTag = assetTag.Trim().ToUpperInvariant();
        Name = name.Trim();
        Category = category;
        Manufacturer = NormalizeOptional(manufacturer);
        Model = NormalizeOptional(model);
        SerialNumber = NormalizeOptional(serialNumber);
        PurchaseDate = purchaseDate;
        Status = AssetStatus.Available;
        CreatedAtUtc = now;
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static Asset Create(
        string assetTag,
        string name,
        AssetCategory category,
        string? manufacturer,
        string? model,
        string? serialNumber,
        DateOnly? purchaseDate,
        DateTimeOffset now)
        => new(assetTag, name, category, manufacturer, model, serialNumber, purchaseDate, now);

    public void AssignTo(Guid userId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("L'utente a cui assegnare l'asset è obbligatorio.");
        }

        if (Status is AssetStatus.Retired)
        {
            throw new DomainException("Un asset dismesso non può essere assegnato.");
        }

        AssignedToUserId = userId;
        AssignedAtUtc = now;
        Status = AssetStatus.Assigned;
    }

    public void Unassign()
    {
        AssignedToUserId = null;
        AssignedAtUtc = null;
        if (Status is AssetStatus.Assigned)
        {
            Status = AssetStatus.Available;
        }
    }

    public void MarkUnderRepair()
    {
        if (Status is AssetStatus.Retired)
        {
            throw new DomainException("Un asset dismesso non può essere messo in riparazione.");
        }

        AssignedToUserId = null;
        AssignedAtUtc = null;
        Status = AssetStatus.UnderRepair;
    }

    public void MarkAvailable()
    {
        if (Status is AssetStatus.Retired)
        {
            throw new DomainException("Un asset dismesso non può tornare disponibile.");
        }

        AssignedToUserId = null;
        AssignedAtUtc = null;
        Status = AssetStatus.Available;
    }

    public void Retire()
    {
        AssignedToUserId = null;
        AssignedAtUtc = null;
        Status = AssetStatus.Retired;
    }
}
