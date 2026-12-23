using Helpdesk.Application.Common.Models;

namespace Helpdesk.Application.Common.Interfaces;

/// <summary>
/// Wraps ASP.NET Core Identity (user creation, password checks, roles) so the
/// Application layer can use it without referencing the web framework.
/// </summary>
public interface IIdentityService
{
    Task<AuthResult> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken = default);
    Task<CreateUserResult> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<AuthResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task<LogoutResult> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
    Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<UserInfo?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserInfo>> GetUsersAsync(CancellationToken cancellationToken = default);
}
