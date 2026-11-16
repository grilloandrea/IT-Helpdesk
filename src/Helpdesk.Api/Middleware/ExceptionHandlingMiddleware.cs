using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Middleware;

/// <summary>
/// Converts application/domain exceptions into RFC 7807 ProblemDetails
/// responses, so controllers stay free of try/catch blocks.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            await HandleAsync(context, exception);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        var statusCode = exception switch
        {
            ValidationException => StatusCodes.Status400BadRequest,
            DomainException => StatusCodes.Status400BadRequest,
            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
            ForbiddenAccessException => StatusCodes.Status403Forbidden,
            NotFoundException => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status500InternalServerError
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Errore non gestito durante la richiesta {Path}", context.Request.Path);
        }
        else
        {
            logger.LogWarning("Richiesta rifiutata ({StatusCode}) su {Path}: {Message}",
                statusCode, context.Request.Path, exception.Message);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                StatusCodes.Status400BadRequest => "Richiesta non valida",
                StatusCodes.Status401Unauthorized => "Non autenticato",
                StatusCodes.Status403Forbidden => "Accesso negato",
                StatusCodes.Status404NotFound => "Risorsa non trovata",
                _ => "Errore interno del server"
            },
            Detail = statusCode >= StatusCodes.Status500InternalServerError
                ? "Si è verificato un errore imprevisto. Contatta l'amministratore."
                : exception.Message,
            Instance = context.Request.Path
        };

        if (exception is ValidationException validationException)
        {
            problem.Extensions["errors"] = validationException.Errors;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }
}
