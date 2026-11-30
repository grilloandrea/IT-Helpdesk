using Helpdesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Abstraction over the EF Core DbContext. Application handlers depend on this
/// interface, never on the concrete Infrastructure implementation.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Ticket> Tickets { get; }
    DbSet<TicketComment> TicketComments { get; }
    DbSet<TicketAttachment> TicketAttachments { get; }
    DbSet<Asset> Assets { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
