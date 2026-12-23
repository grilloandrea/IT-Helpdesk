using System.Net;
using System.Text.Json;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Services;

public sealed class TokenRefresherTests
{
    [Fact]
    public async Task TryRefreshAsync_ValidSession_RotatesAndSavesSession()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.AdminProfile();
        harness.SetStoredSession(TestData.Session(profile, "old-access", "old-refresh"));
        var stateNotifications = 0;
        harness.AuthenticationStateProvider.AuthenticationStateChanged += _ => stateNotifications++;
        harness.Http.Handler = (request, _) =>
        {
            Assert.Equal("api/auth/refresh", request.ApiPath());
            return Task.FromResult(TestResponses.Json(
                HttpStatusCode.OK,
                TestData.AuthResponse(profile, "new-access", "new-refresh")));
        };

        var refreshed = await harness.TokenRefresher.TryRefreshAsync();

        Assert.True(refreshed);
        var session = await harness.TokenStore.GetSessionAsync();
        Assert.NotNull(session);
        Assert.Equal("new-access", session.AccessToken);
        Assert.Equal("new-refresh", session.RefreshToken);
        Assert.True(stateNotifications > 0);
        var body = Assert.Single(harness.Http.Requests).Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("old-refresh", document.RootElement.GetProperty("refreshToken").GetString());
    }

    [Fact]
    public async Task TryRefreshAsync_Rejected_ClearsSessionAndMarksExpired()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.TechnicianProfile()));
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));

        var refreshed = await harness.TokenRefresher.TryRefreshAsync();

        Assert.False(refreshed);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.True(harness.AuthenticationStateProvider.SessionExpired);
        var state = await harness.AuthenticationStateProvider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task TryRefreshAsync_NetworkError_KeepsSessionAndDoesNotMarkExpired()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.EndUserProfile()));
        harness.Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");

        var refreshed = await harness.TokenRefresher.TryRefreshAsync();

        Assert.False(refreshed);
        Assert.NotNull(await harness.TokenStore.GetSessionAsync());
        Assert.False(harness.AuthenticationStateProvider.SessionExpired);
    }

    [Fact]
    public async Task TryRefreshAsync_ExpiredRefreshToken_ClearsSessionWithoutHttpCall()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            refreshTokenExpiresAtUtc: TestData.Past));

        var refreshed = await harness.TokenRefresher.TryRefreshAsync();

        Assert.False(refreshed);
        Assert.Null(await harness.TokenStore.GetSessionAsync());
        Assert.True(harness.AuthenticationStateProvider.SessionExpired);
        Assert.Empty(harness.Http.Requests);
    }

    [Fact]
    public async Task TryRefreshAsync_NoSession_ReturnsFalseWithoutHttpCall()
    {
        var harness = new WebServiceHarness();

        var refreshed = await harness.TokenRefresher.TryRefreshAsync();

        Assert.False(refreshed);
        Assert.Empty(harness.Http.Requests);
    }

    [Fact]
    public async Task TryRefreshAsync_ConcurrentCallsWithSameFailedToken_OnlyOneHttpRefresh()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.AdminProfile();
        harness.SetStoredSession(TestData.Session(profile, "old-access", "old-refresh"));
        var refreshStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCalls = 0;
        harness.Http.Handler = async (request, _) =>
        {
            Assert.Equal("api/auth/refresh", request.ApiPath());
            Interlocked.Increment(ref refreshCalls);
            refreshStarted.TrySetResult();
            await releaseRefresh.Task;
            return TestResponses.Json(
                HttpStatusCode.OK,
                TestData.AuthResponse(profile, "new-access", "new-refresh"));
        };

        var first = harness.TokenRefresher.TryRefreshAsync(CancellationToken.None, "old-access");
        await refreshStarted.Task;
        var second = harness.TokenRefresher.TryRefreshAsync(CancellationToken.None, "old-access");
        releaseRefresh.SetResult();

        Assert.True(await first);
        Assert.True(await second);
        Assert.Equal(1, refreshCalls);
        Assert.Equal("new-access", (await harness.TokenStore.GetSessionAsync())?.AccessToken);
    }
}
