using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Entities;

namespace Helpdesk.Application.Tickets;

public static class TicketAccess
{
    /// <summary>
    /// Admins and technicians can see every ticket; end users only their own.
    /// </summary>
    public static bool CanAccess(Ticket ticket, Guid userId, ICurrentUserService currentUser)
        => currentUser.IsInRole(Roles.Admin)
           || currentUser.IsInRole(Roles.Technician)
           || ticket.CreatedByUserId == userId;

    /// <summary>
    /// Only the owner or a technician/admin can interact with a ticket.
    /// </summary>
    public static void EnsureCanAccess(Ticket ticket, Guid userId, ICurrentUserService currentUser)
    {
        if (!CanAccess(ticket, userId, currentUser))
        {
            throw new Common.Exceptions.ForbiddenAccessException("Non puoi accedere a questo ticket.");
        }
    }
}
