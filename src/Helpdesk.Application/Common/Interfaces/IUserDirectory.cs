using Helpdesk.Application.Common.Models;

namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Small read-only user lookup used when mapping tickets/assets to names.
/// Implemented by the same class as IIdentityService.
/// </summary>
public interface IUserDirectory
{
    Task<UserInfo?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserInfo>> GetByIdsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);
}
