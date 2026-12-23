using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.Web.Services;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Services;

public sealed class TokenStoreTests
{
    [Fact]
    public async Task GetSessionAsync_StorageAbsent_ReturnsNull()
    {
        var js = new FakeJsRuntime();
        var store = new TokenStore(js);

        var session = await store.GetSessionAsync();

        Assert.Null(session);
        Assert.Equal("sessionStorage.getItem", Assert.Single(js.Invocations).Identifier);
    }

    [Fact]
    public async Task GetSessionAsync_CorruptJson_ReturnsNull()
    {
        var js = new FakeJsRuntime { ["helpdesk.session"] = "{not-valid-json" };
        var store = new TokenStore(js);

        var session = await store.GetSessionAsync();

        Assert.Null(session);
    }

    [Fact]
    public async Task GetSessionAsync_StorageBlocked_ReturnsNullAndKeepsWorkingInMemory()
    {
        var js = new FakeJsRuntime { Blocked = true };
        var store = new TokenStore(js);
        var expected = TestData.Session(TestData.AdminProfile());

        Assert.Null(await store.GetSessionAsync());

        await store.SaveAsync(expected);

        var cached = await store.GetSessionAsync();
        Assert.NotNull(cached);
        Assert.Equal(expected.AccessToken, cached.AccessToken);
        Assert.Equal(expected.RefreshToken, cached.RefreshToken);

        await store.ClearAsync();
        Assert.Null(await store.GetSessionAsync());
        Assert.Single(js.Invocations);
    }

    [Fact]
    public async Task SaveAsync_StorageBlockedOnWrite_KeepsSessionInMemory()
    {
        var js = new FakeJsRuntime();
        var store = new TokenStore(js);
        var expected = TestData.Session(TestData.TechnicianProfile());
        js.Blocked = true;

        await store.SaveAsync(expected);

        var cached = await store.GetSessionAsync();
        Assert.NotNull(cached);
        Assert.Equal(expected.AccessToken, cached.AccessToken);

        await store.ClearAsync();
        Assert.Null(await store.GetSessionAsync());
        Assert.Single(js.Invocations);
    }

    [Fact]
    public async Task SaveAsync_AndClearAsync_PersistInSessionStorage()
    {
        var js = new FakeJsRuntime();
        var store = new TokenStore(js);
        var expected = TestData.Session(TestData.EndUserProfile());

        await store.SaveAsync(expected);

        var persisted = js["helpdesk.session"];
        Assert.NotNull(persisted);
        using (var document = JsonDocument.Parse(persisted))
        {
            Assert.Equal(expected.AccessToken, document.RootElement.GetProperty("accessToken").GetString());
            Assert.Equal(expected.RefreshToken, document.RootElement.GetProperty("refreshToken").GetString());
        }

        var reloaded = await new TokenStore(js).GetSessionAsync();
        Assert.NotNull(reloaded);
        Assert.Equal(expected.User.Email, reloaded.User.Email);

        await store.ClearAsync();
        Assert.Null(js["helpdesk.session"]);
    }

    [Fact]
    public async Task GetAccessTokenAsync_NoSession_ReturnsNull()
    {
        var store = new TokenStore(new FakeJsRuntime());

        Assert.Null(await store.GetAccessTokenAsync());
    }

    [Fact]
    public async Task GetAccessTokenAsync_StoredSession_ReturnsAccessToken()
    {
        var js = new FakeJsRuntime();
        var store = new TokenStore(js);
        var session = TestData.Session(TestData.AdminProfile(), accessToken: "token-value");
        js["helpdesk.session"] = JsonSerializer.Serialize(session, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal("token-value", await store.GetAccessTokenAsync());
    }
}
