using System.Net;

namespace Helpdesk.Web.Models;

/// <summary>
/// RFC 7807 problem document returned by the API. Field errors are present only
/// for validation failures and use the server property names (PascalCase).
/// </summary>
public sealed record ApiProblem(
    string? Title,
    string? Detail,
    int? Status,
    Dictionary<string, string[]>? Errors);

/// <summary>
/// Represents a non-successful API response. The message is safe to show to the
/// user: it comes from the server problem document or from a generic fallback.
/// </summary>
public sealed class ApiException : Exception
{
    private static readonly IReadOnlyDictionary<string, string[]> EmptyErrors =
        new Dictionary<string, string[]>();

    public ApiException(HttpStatusCode statusCode, ApiProblem? problem)
        : base(BuildMessage(statusCode, problem))
    {
        StatusCode = statusCode;
        Title = problem?.Title;
        FieldErrors = problem?.Errors is { Count: > 0 } errors
            ? new Dictionary<string, string[]>(errors, StringComparer.OrdinalIgnoreCase)
            : EmptyErrors;
    }

    public HttpStatusCode StatusCode { get; }

    public string? Title { get; }

    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;

    public IReadOnlyList<string> ErrorsFor(string field)
        => FieldErrors.TryGetValue(field, out var messages) ? messages : Array.Empty<string>();

    private static string BuildMessage(HttpStatusCode statusCode, ApiProblem? problem)
    {
        var detail = problem?.Detail;
        if (!string.IsNullOrWhiteSpace(detail))
        {
            return detail;
        }

        var title = problem?.Title;
        if (!string.IsNullOrWhiteSpace(title))
        {
            return title;
        }

        return statusCode switch
        {
            HttpStatusCode.BadRequest => "La richiesta non è valida.",
            HttpStatusCode.Unauthorized => "La sessione è scaduta. Accedi di nuovo.",
            HttpStatusCode.Forbidden => "Non hai i permessi per questa operazione.",
            HttpStatusCode.NotFound => "La risorsa richiesta non esiste.",
            HttpStatusCode.Conflict => "L'operazione è in conflitto con lo stato attuale della risorsa.",
            _ => "Si è verificato un errore imprevisto. Riprova."
        };
    }
}
