using FluentValidation;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Enums;
using Helpdesk.Domain.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Assets.Commands.UpdateAssetStatus;

public sealed record UpdateAssetStatusCommand(Guid AssetId, AssetStatus Status) : IRequest<Unit>;

public sealed class UpdateAssetStatusCommandValidator : AbstractValidator<UpdateAssetStatusCommand>
{
    public UpdateAssetStatusCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Status)
            .Must(status => status is not AssetStatus.Assigned)
            .WithMessage("Usa l'endpoint di assegnazione per assegnare un asset a un dipendente.");
    }
}

public sealed class UpdateAssetStatusCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UpdateAssetStatusCommand, Unit>
{
    public async Task<Unit> Handle(UpdateAssetStatusCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.Assets
            .FirstOrDefaultAsync(a => a.Id == request.AssetId, cancellationToken)
            ?? throw new NotFoundException("Asset non trovato.");

        switch (request.Status)
        {
            case AssetStatus.Available:
                asset.MarkAvailable();
                break;
            case AssetStatus.UnderRepair:
                asset.MarkUnderRepair();
                break;
            case AssetStatus.Retired:
                asset.Retire();
                break;
            default:
                throw new DomainException("Stato asset non supportato da questo endpoint.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
