using FluentValidation;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using MediatR;

namespace Helpdesk.Application.Assets.Commands.CreateAsset;

public sealed record CreateAssetCommand(
    string AssetTag,
    string Name,
    AssetCategory Category,
    string? Manufacturer = null,
    string? Model = null,
    string? SerialNumber = null,
    DateOnly? PurchaseDate = null) : IRequest<Guid>;

public sealed class CreateAssetCommandValidator : AbstractValidator<CreateAssetCommand>
{
    public CreateAssetCommandValidator()
    {
        RuleFor(x => x.AssetTag)
            .NotEmpty().WithMessage("L'asset tag è obbligatorio.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Il nome dell'asset è obbligatorio.")
            .MaximumLength(200);

        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Manufacturer).MaximumLength(100);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.PurchaseDate)
            .LessThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow))
            .When(x => x.PurchaseDate.HasValue)
            .WithMessage("La data di acquisto non può essere nel futuro.");
    }
}

public sealed class CreateAssetCommandHandler(
    IApplicationDbContext dbContext,
    IDateTimeProvider clock)
    : IRequestHandler<CreateAssetCommand, Guid>
{
    public async Task<Guid> Handle(CreateAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = Asset.Create(
            request.AssetTag,
            request.Name,
            request.Category,
            request.Manufacturer,
            request.Model,
            request.SerialNumber,
            request.PurchaseDate,
            clock.UtcNow);

        dbContext.Assets.Add(asset);
        await dbContext.SaveChangesAsync(cancellationToken);

        return asset.Id;
    }
}
