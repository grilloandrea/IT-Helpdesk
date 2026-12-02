using System.Globalization;

namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation helpers for asset labels and formatting. Status transitions and
/// permissions stay on the server; this type only translates values for the UI.
/// </summary>
public static class AssetDisplay
{
    public static IReadOnlyList<AssetStatus> Statuses { get; } = Enum.GetValues<AssetStatus>();

    public static IReadOnlyList<AssetCategory> Categories { get; } = Enum.GetValues<AssetCategory>();

    /// <summary>Statuses accepted by the dedicated status endpoint (assignment is separate).</summary>
    public static IReadOnlyList<AssetStatus> EditableStatuses { get; } =
        [AssetStatus.Available, AssetStatus.UnderRepair, AssetStatus.Retired];

    public static string StatusLabel(AssetStatus status) => status switch
    {
        AssetStatus.Available => "Disponibile",
        AssetStatus.Assigned => "Assegnato",
        AssetStatus.UnderRepair => "In riparazione",
        AssetStatus.Retired => "Dismesso",
        _ => status.ToString()
    };

    public static string StatusCssSuffix(AssetStatus status) => status.ToString().ToLowerInvariant();

    public static string CategoryLabel(AssetCategory category) => category switch
    {
        AssetCategory.Laptop => "Laptop",
        AssetCategory.Desktop => "Desktop",
        AssetCategory.Monitor => "Monitor",
        AssetCategory.Phone => "Telefono",
        AssetCategory.Peripheral => "Periferica",
        AssetCategory.Other => "Altro",
        _ => category.ToString()
    };

    public static string FormatDate(DateOnly? value)
        => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";

    public static string FormatDate(DateTimeOffset? value)
        => value is { } date ? TicketDisplay.FormatDate(date) : "—";
}
