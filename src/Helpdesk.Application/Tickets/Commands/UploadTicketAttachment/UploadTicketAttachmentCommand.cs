using FluentValidation;
using Helpdesk.Application.Common.Audit;
using Helpdesk.Application.Common.Exceptions;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Tickets.Commands.UploadTicketAttachment;

public sealed record UploadTicketAttachmentCommand(
    Guid TicketId,
    string FileName,
    string ContentType,
    long SizeBytes,
    Stream Content) : IRequest<Guid>;

public sealed class UploadTicketAttachmentCommandValidator : AbstractValidator<UploadTicketAttachmentCommand>
{
    public UploadTicketAttachmentCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Il ticket è obbligatorio.");

        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("Il nome del file è obbligatorio.")
            .Must(TicketAttachment.IsSafeFileName).WithMessage("Il nome del file non è valido.")
            .Must(TicketAttachment.IsAllowedExtension)
            .WithMessage($"Tipo di file non consentito. Estensioni ammesse: {string.Join(", ", TicketAttachment.AllowedExtensions)}.");

        RuleFor(x => x.ContentType)
            .NotEmpty().WithMessage("Il tipo di contenuto del file è obbligatorio.")
            .Must((command, contentType) => TicketAttachment.IsAllowedContentType(command.FileName, contentType))
            .WithMessage("Il tipo di contenuto del file non è consentito.");

        RuleFor(x => x.SizeBytes)
            .GreaterThan(0).WithMessage("Il file non può essere vuoto.")
            .LessThanOrEqualTo(TicketAttachment.MaxFileSizeBytes)
            .WithMessage($"Il file non può superare {TicketAttachment.MaxFileSizeBytes / (1024 * 1024)} MB.");

        RuleFor(x => x.Content)
            .NotNull().WithMessage("Il contenuto del file è obbligatorio.");
    }
}

public sealed class UploadTicketAttachmentCommandHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IAttachmentStorage attachmentStorage)
    : IRequestHandler<UploadTicketAttachmentCommand, Guid>
{
    public async Task<Guid> Handle(UploadTicketAttachmentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new ForbiddenAccessException("Devi essere autenticato per allegare un file.");

        var ticket = await dbContext.Tickets
            .FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException("Ticket non trovato.");

        TicketAccess.EnsureCanAccess(ticket, userId, currentUser);

        var extension = Path.GetExtension(request.FileName);
        var storageKey = await attachmentStorage.SaveAsync(request.Content, extension, cancellationToken);

        try
        {
            var now = clock.UtcNow;
            var attachment = ticket.AddAttachment(
                userId,
                request.FileName,
                request.ContentType,
                request.SizeBytes,
                storageKey,
                now);

            // The key is generated in memory, so the entity must be explicitly
            // marked as new instead of being discovered as an existing row.
            dbContext.TicketAttachments.Add(attachment);

            AuditTrail.Record(
                dbContext,
                now,
                currentUser,
                AuditAction.TicketAttachmentUploaded,
                AuditResourceType.Ticket,
                ticket.Id,
                AuditMetadata.Create(new Dictionary<string, string?>
                {
                    ["attachmentId"] = attachment.Id.ToString(),
                    ["fileName"] = attachment.OriginalFileName,
                    ["contentType"] = attachment.ContentType,
                    ["sizeBytes"] = attachment.SizeBytes.ToString()
                }));

            await dbContext.SaveChangesAsync(cancellationToken);
            return attachment.Id;
        }
        catch
        {
            await attachmentStorage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }
    }
}
