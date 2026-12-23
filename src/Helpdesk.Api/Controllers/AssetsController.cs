using Helpdesk.Api.Contracts;
using Helpdesk.Application.Assets.Commands.AssignAsset;
using Helpdesk.Application.Assets.Commands.CreateAsset;
using Helpdesk.Application.Assets.Commands.UnassignAsset;
using Helpdesk.Application.Assets.Commands.UpdateAssetStatus;
using Helpdesk.Application.Assets.Queries.GetAssetAssignees;
using Helpdesk.Application.Assets.Queries.GetAssetById;
using Helpdesk.Application.Assets.Queries.GetAssets;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Helpdesk.Api.Controllers;

[ApiController]
[Route("api/assets")]
[Authorize]
public sealed class AssetsController(IMediator mediator) : ControllerBase
{
    /// <summary>Elenca gli asset visibili all'utente corrente.</summary>
    [HttpGet]
    public async Task<IActionResult> GetAssets(
        [FromQuery] AssetStatus? status,
        [FromQuery] AssetCategory? category,
        [FromQuery] bool? assignedToMe,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => Ok(await mediator.Send(
            new GetAssetsQuery(status, category, assignedToMe, search),
            cancellationToken));

    /// <summary>Elenca gli utenti assegnabili agli asset (Admin o Tecnico).</summary>
    [HttpGet("assignees")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> GetAssignees(CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetAssetAssigneesQuery(), cancellationToken));

    /// <summary>Dettaglio di un asset.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetAssetByIdQuery(id), cancellationToken));

    /// <summary>Crea un nuovo asset in inventario (solo Admin).</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CreateAssetCommand command, CancellationToken cancellationToken)
    {
        var id = await mediator.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    /// <summary>Assegna un asset a un dipendente (Admin o Tecnico).</summary>
    [HttpPut("{id:guid}/assign")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> Assign(Guid id, AssignAssetRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new AssignAssetCommand(id, request.UserId), cancellationToken);
        return NoContent();
    }

    /// <summary>Rimuove l'assegnazione di un asset (Admin o Tecnico).</summary>
    [HttpPut("{id:guid}/unassign")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> Unassign(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new UnassignAssetCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Aggiorna lo stato operativo dell'asset (Admin o Tecnico).</summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Technician}")]
    public async Task<IActionResult> UpdateStatus(Guid id, UpdateAssetStatusRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new UpdateAssetStatusCommand(id, request.Status), cancellationToken);
        return NoContent();
    }
}
