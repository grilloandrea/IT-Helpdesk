using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Infrastructure.Services;

/// <summary>
/// Adapter between the Application layer and ASP.NET Core Identity.
/// Implements both IIdentityService (write/auth) and IUserDirectory (lookups)
/// so a single scoped instance serves the whole request.
/// </summary>
public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IJwtTokenService jwtTokenService)
    : IIdentityService, IUserDirectory
{
    public async Task<AuthResult> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
        {
            return AuthResult.Failure("Esiste già un utente con questa email.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Department = request.Department.Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return AuthResult.Failure(createResult.Errors.Select(e => e.Description).ToArray());
        }

        if (!await roleManager.RoleExistsAsync(request.Role))
        {
            await roleManager.CreateAsync(new IdentityRole<Guid>(request.Role) { Id = Guid.NewGuid() });
        }

        var roleResult = await userManager.AddToRoleAsync(user, request.Role);
        if (!roleResult.Succeeded)
        {
            return AuthResult.Failure(roleResult.Errors.Select(e => e.Description).ToArray());
        }

        var info = await ToUserInfoAsync(user);
        var (token, expiresAt) = jwtTokenService.CreateToken(info);

        return AuthResult.Success(token, expiresAt, info);
    }

    public async Task<AuthResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || !await userManager.CheckPasswordAsync(user, password))
        {
            return AuthResult.Failure("Email o password non corretti.");
        }

        var info = await ToUserInfoAsync(user);
        var (token, expiresAt) = jwtTokenService.CreateToken(info);

        return AuthResult.Success(token, expiresAt, info);
    }

    public async Task<UserInfo?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null ? null : await ToUserInfoAsync(user);
    }

    public async Task<IReadOnlyList<UserInfo>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await userManager.Users.AsNoTracking().ToListAsync(cancellationToken);
        var result = new List<UserInfo>(users.Count);

        foreach (var user in users)
        {
            result.Add(await ToUserInfoAsync(user));
        }

        return result;
    }

    public Task<UserInfo?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => GetUserAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<UserInfo>> GetByIdsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var users = await userManager.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(cancellationToken);

        var result = new List<UserInfo>(users.Count);
        foreach (var user in users)
        {
            result.Add(await ToUserInfoAsync(user));
        }

        return result;
    }

    private async Task<UserInfo> ToUserInfoAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);

        return new UserInfo(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.Department,
            roles.ToList());
    }
}
