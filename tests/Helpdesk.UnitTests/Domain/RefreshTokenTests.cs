using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Exceptions;

namespace Helpdesk.UnitTests.Domain;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();
    private const string TokenHash = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Fact]
    public void Create_ShouldStartActiveWithExpiry()
    {
        var token = RefreshToken.Create(UserId, TokenHash, Now.AddDays(14), Now);

        Assert.Equal(UserId, token.UserId);
        Assert.Equal(TokenHash, token.TokenHash);
        Assert.Equal(Now, token.CreatedAtUtc);
        Assert.Equal(Now.AddDays(14), token.ExpiresAtUtc);
        Assert.True(token.IsActive(Now));
    }

    [Fact]
    public void Create_WithPastExpiry_ShouldThrow()
    {
        Assert.Throws<DomainException>(() =>
            RefreshToken.Create(UserId, TokenHash, Now, Now));
    }

    [Fact]
    public void IsActive_AfterExpiry_ShouldBeFalse()
    {
        var token = RefreshToken.Create(UserId, TokenHash, Now.AddDays(1), Now);

        Assert.False(token.IsActive(Now.AddDays(1).AddSeconds(1)));
    }

    [Fact]
    public void Revoke_ShouldMakeTokenInactiveAndRecordReplacement()
    {
        var token = RefreshToken.Create(UserId, TokenHash, Now.AddDays(14), Now);
        const string replacementHash = "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789";

        token.Revoke(Now.AddHours(1), replacementHash);

        Assert.False(token.IsActive(Now.AddHours(2)));
        Assert.Equal(Now.AddHours(1), token.RevokedAtUtc);
        Assert.Equal(replacementHash, token.ReplacedByTokenHash);
    }
}
