using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation model for ticket creation. These annotations give immediate
/// feedback only: the API re-runs its FluentValidation rules and is the final
/// authority on accepted values.
/// </summary>
public sealed class CreateTicketModel
{
    [Required(ErrorMessage = "Il titolo è obbligatorio.")]
    [StringLength(200, ErrorMessage = "Il titolo non può superare 200 caratteri.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "La descrizione è obbligatoria.")]
    [StringLength(4000, ErrorMessage = "La descrizione non può superare 4000 caratteri.")]
    public string Description { get; set; } = string.Empty;

    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
}

/// <summary>
/// Presentation model for a new comment. The API applies the same limits.
/// </summary>
public sealed class CommentModel
{
    [Required(ErrorMessage = "Il commento non può essere vuoto.")]
    [StringLength(4000, ErrorMessage = "Il commento non può superare 4000 caratteri.")]
    public string Body { get; set; } = string.Empty;
}
