using System.Security.Cryptography;
using System.Text;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Application.Common.Models;
using Helpdesk.Domain.Entities;
using Helpdesk.Infrastructure.Identity;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Helpdesk.Infrastructure.Services;

/// <summary>
/// Adapter between the Application layer and ASP.NET Core Identity.
/// Implements both IIdentityService (write/auth) and IUserDirectory (lookups)
/// so a single scoped instance serves the whole request.
/// </summary>
public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IJwtTokenService jwtTokenService,
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtSettings,
    IDateTimeProvider clock)
    : IIdentityService, IUserDirectory
{
    private const int RefreshTokenBytes = 64;

    public async Task<AuthResult> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
    {
        var outcome = await CreateUserInternalAsync(
            new CreateUserRequest(
                request.Email,
                request.Password,
                request.FirstName,
                request.LastName,
                request.Department,
                request.Role));

        if (!outcome.Succeeded || outcome.User is null)
        {
            return AuthResult.Failure(outcome.Errors.ToArray());
        }

        return await CreateAuthResultAsync(outcome.User, cancellationToken);
    }

    public async Task<CreateUserResult> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var outcome = await CreateUserInternalAsync(request);
        if (!outcome.Succeeded || outcome.User is null)
        {
            return CreateUserResult.Failure(outcome.Errors.ToArray());
        }

        var info = await ToUserInfoAsync(outcome.User);
        return CreateUserResult.Success(info);
    }

    private async Task<UserCreationOutcome> CreateUserInternalAsync(CreateUserRequest request)
    {
        var existing = await userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
        {
            return UserCreationOutcome.Failure("Esiste già un utente con questa email.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Department = request.Department.Trim(),
            CreatedAtUtc = clock.UtcNow
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return UserCreationOutcome.Failure(createResult.Errors.Select(e => e.Description).ToArray());
        }

        if (!await roleManager.RoleExistsAsync(request.Role))
        {
            await roleManager.CreateAsync(new IdentityRole<Guid>(request.Role) { Id = Guid.NewGuid() });
        }

        var roleResult = await userManager.AddToRoleAsync(user, request.Role);
        if (!roleResult.Succeeded)
        {
            return UserCreationOutcome.Failure(roleResult.Errors.Select(e => e.Description).ToArray());
        }

        return UserCreationOutcome.Success(user);
    }

    public async Task<AuthResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || !await userManager.CheckPasswordAsync(user, password))
        {
            return AuthResult.Failure("Email o password non corretti.");
        }

        return await CreateAuthResultAsync(user, cancellationToken);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthResult.Failure("Refresh token non valido o scaduto.");
        }

        var now = clock.UtcNow;
        var tokenHash = HashToken(refreshToken);

        var existing = await dbContext.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

        if (existing is null || !existing.IsActive(now))
        {
            return AuthResult.Failure("Refresh token non valido o scaduto.");
        }

        var user = await userManager.FindByIdAsync(existing.UserId.ToString());
        if (user is null)
        {
            return AuthResult.Failure("Refresh token non valido o scaduto.");
        }

        var info = await ToUserInfoAsync(user);
        var replacement = CreateRefreshTokenSecret(now);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Conditional update makes a concurrent reuse of the same token lose:
        // only one request can move the row from active to revoked.
        var updated = await dbContext.RefreshTokens
            .Where(token => token.Id == existing.Id
                && token.RevokedAtUtc == null
                && token.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.RevokedAtUtc, now)
                    .SetProperty(token => token.ReplacedByTokenHash, replacement.TokenHash),
                cancellationToken);

        if (updated != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AuthResult.Failure("Refresh token non valido o scaduto.");
        }

        dbContext.RefreshTokens.Add(RefreshToken.Create(
            existing.UserId,
            replacement.TokenHash,
            replacement.ExpiresAtUtc,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var (token, expiresAtUtc) = jwtTokenService.CreateToken(info);

        return AuthResult.Success(
            token,
            expiresAtUtc,
            replacement.Token,
            replacement.ExpiresAtUtc,
            info);
    }

    public async Task<LogoutResult> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return LogoutResult.NotRevoked;
        }

        var now = clock.UtcNow;
        var tokenHash = HashToken(refreshToken);

        var existing = await dbContext.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(
                token => token.TokenHash == tokenHash && token.RevokedAtUtc == null,
                cancellationToken);

        if (existing is null)
        {
            return LogoutResult.NotRevoked;
        }

        var updated = await dbContext.RefreshTokens
            .Where(token => token.Id == existing.Id && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevokedAtUtc, now),
                cancellationToken);

        return updated == 1
            ? new LogoutResult(true, existing.UserId, existing.Id)
            : LogoutResult.NotRevoked;
    }

    public async Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user?.Id;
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

    private async Task<AuthResult> CreateAuthResultAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var info = await ToUserInfoAsync(user);
        var (token, expiresAtUtc) = jwtTokenService.CreateToken(info);
        var refreshToken = CreateRefreshTokenSecret(now);

        dbContext.RefreshTokens.Add(RefreshToken.Create(
            user.Id,
            refreshToken.TokenHash,
            refreshToken.ExpiresAtUtc,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return AuthResult.Success(
            token,
            expiresAtUtc,
            refreshToken.Token,
            refreshToken.ExpiresAtUtc,
            info);
    }

    private RefreshTokenSecret CreateRefreshTokenSecret(DateTimeOffset now)
    {
        var expiryDays = jwtSettings.Value.RefreshTokenExpiryDays;
        if (expiryDays <= 0)
        {
            throw new InvalidOperationException("Jwt:RefreshTokenExpiryDays deve essere maggiore di zero.");
        }

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(RefreshTokenBytes));
        var tokenHash = HashToken(rawToken);

        return new RefreshTokenSecret(rawToken, tokenHash, now.AddDays(expiryDays));
    }

    private static string HashToken(string rawToken)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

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

    private sealed record RefreshTokenSecret(
        string Token,
        string TokenHash,
        DateTimeOffset ExpiresAtUtc);

    private sealed record UserCreationOutcome(
        bool Succeeded,
        IReadOnlyList<string> Errors,
        ApplicationUser? User)
    {
        public static UserCreationOutcome Success(ApplicationUser user)
            => new(true, [], user);

        public static UserCreationOutcome Failure(params string[] errors)
            => new(false, errors, null);
    }
}
