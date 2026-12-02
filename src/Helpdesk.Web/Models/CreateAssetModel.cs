using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation model for asset creation. Annotations only give immediate
/// feedback: the API re-runs its FluentValidation rules and domain invariants.
/// </summary>
public sealed class CreateAssetModel
{
    [Required(ErrorMessage = "L'asset tag è obbligatorio.")]
    [StringLength(50, ErrorMessage = "L'asset tag non può superare 50 caratteri.")]
    public string AssetTag { get; set; } = string.Empty;

    [Required(ErrorMessage = "Il nome dell'asset è obbligatorio.")]
    [StringLength(200, ErrorMessage = "Il nome non può superare 200 caratteri.")]
    public string Name { get; set; } = string.Empty;

    public AssetCategory Category { get; set; } = AssetCategory.Laptop;

    [StringLength(100, ErrorMessage = "Il produttore non può superare 100 caratteri.")]
    public string? Manufacturer { get; set; }

    [StringLength(100, ErrorMessage = "Il modello non può superare 100 caratteri.")]
    public string? Model { get; set; }

    [StringLength(100, ErrorMessage = "Il numero di serie non può superare 100 caratteri.")]
    public string? SerialNumber { get; set; }

    public DateTime? PurchaseDate { get; set; }
}
