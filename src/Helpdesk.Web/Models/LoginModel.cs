using System.ComponentModel.DataAnnotations;

namespace Helpdesk.Web.Models;

public sealed class LoginModel
{
    [Required(ErrorMessage = "Inserisci l'email.")]
    [EmailAddress(ErrorMessage = "Inserisci un'email valida.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Inserisci la password.")]
    public string Password { get; set; } = string.Empty;
}
