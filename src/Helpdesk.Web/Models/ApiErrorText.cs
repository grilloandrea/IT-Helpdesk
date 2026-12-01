namespace Helpdesk.Web.Models;

/// <summary>
/// Turns API and transport failures into short Italian messages suitable for
/// the UI. Validation field errors are flattened when present.
/// </summary>
public static class ApiErrorText
{
    public static string Describe(Exception exception) => exception switch
    {
        ApiException api when api.FieldErrors.Count > 0 => string.Join(
            " ",
            api.FieldErrors.SelectMany(pair => pair.Value).Distinct(StringComparer.Ordinal)),
        ApiException api => api.Message,
        HttpRequestException => "Impossibile contattare l'API. Verifica che sia avviata e riprova.",
        OperationCanceledException => "La richiesta è scaduta. Riprova.",
        _ => "Si è verificato un errore imprevisto. Riprova."
    };
}
