using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation model for Admin user creation. Annotations only give immediate
/// feedback; the API re-runs FluentValidation and is the final authority on
/// roles, uniqueness and password policy.
/// </summary>
public sealed class CreateUserModel
{
    [Required(ErrorMessage = "Inserisci l'email.")]
    [EmailAddress(ErrorMessage = "Inserisci un'email valida.")]
    [StringLength(256, ErrorMessage = "L'email non può superare 256 caratteri.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Inserisci la password.")]
    [MinLength(8, ErrorMessage = "La password deve contenere almeno 8 caratteri.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Il nome è obbligatorio.")]
    [StringLength(100, ErrorMessage = "Il nome non può superare 100 caratteri.")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Il cognome è obbligatorio.")]
    [StringLength(100, ErrorMessage = "Il cognome non può superare 100 caratteri.")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Il reparto è obbligatorio.")]
    [StringLength(100, ErrorMessage = "Il reparto non può superare 100 caratteri.")]
    public string Department { get; set; } = string.Empty;

    [Required(ErrorMessage = "Il ruolo è obbligatorio.")]
    public string Role { get; set; } = AppRoles.EndUser;
}
