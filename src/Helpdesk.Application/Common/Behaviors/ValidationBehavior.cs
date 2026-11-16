using FluentValidation;
using Helpdesk.Application.Common.Exceptions;
using MediatR;
using ValidationException = Helpdesk.Application.Common.Exceptions.ValidationException;

namespace Helpdesk.Application.Common.Behaviors;

/// <summary>
/// MediatR pipeline behavior: runs every FluentValidation validator registered
/// for a command/query before the handler executes.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!validators.Any())
        {
            return await next();
        }

        var context = new ValidationContext<TRequest>(request);

        var failures = validators
            .Select(v => v.Validate(context))
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .ToList();

        if (failures.Count != 0)
        {
            throw new ValidationException(failures);
        }

        return await next();
    }
}
