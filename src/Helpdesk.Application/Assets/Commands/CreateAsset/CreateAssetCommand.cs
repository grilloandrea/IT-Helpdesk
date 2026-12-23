using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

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
    public CreateAssetCommandValidator(IDateTimeProvider clock)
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
            .Must(date => !date.HasValue
                || date.Value <= DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            .WithMessage("La data di acquisto non può essere nel futuro.");
    }
}

public sealed class CreateAssetCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<CreateAssetCommand, Guid>
{
    public async Task<Guid> Handle(CreateAssetCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var asset = Asset.Create(
            request.AssetTag,
            request.Name,
            request.Category,
            request.Manufacturer,
            request.Model,
            request.SerialNumber,
            request.PurchaseDate,
            now);

        if (await dbContext.Assets.AnyAsync(a => a.AssetTag == asset.AssetTag, cancellationToken))
        {
            throw new DomainException("Esiste già un asset con questo codice asset.");
        }

        if (asset.SerialNumber is not null
            && await dbContext.Assets.AnyAsync(a => a.SerialNumber == asset.SerialNumber, cancellationToken))
        {
            throw new DomainException("Esiste già un asset con questo numero di serie.");
        }

        dbContext.Assets.Add(asset);

        AuditTrail.Record(
            dbContext,
            now,
            currentUser,
            AuditAction.AssetCreated,
            AuditResourceType.Asset,
            asset.Id,
            AuditMetadata.Create(new Dictionary<string, string?>
            {
                ["assetTag"] = asset.AssetTag,
                ["category"] = asset.Category.ToString(),
                ["status"] = asset.Status.ToString()
            }));

        await dbContext.SaveChangesAsync(cancellationToken);

        return asset.Id;
    }
}
