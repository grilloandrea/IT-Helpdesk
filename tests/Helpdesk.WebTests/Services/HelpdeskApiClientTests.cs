using System.Net;
using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Services;

public sealed class HelpdeskApiClientTests
{
    [Fact]
    public async Task GetTicketsAsync_AttachesBearerAndBuildsQuery()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.AdminProfile(), accessToken: "token-123"));
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            new[] { TestData.TicketSummary() }));

        var tickets = await harness.HelpdeskApiClient.GetTicketsAsync(
            TicketStatus.InProgress,
            TicketPriority.High,
            assignedToMe: true,
            search: "stampante");

        var request = Assert.Single(harness.Http.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Equal(
            "api/tickets?status=InProgress&priority=High&assignedToMe=true&search=stampante",
            request.PathAndQuery);
        Assert.Equal("Bearer token-123", request.Authorization);
        Assert.Single(tickets);
    }

    [Fact]
    public async Task SendAsync_401ThenRefreshSuccess_RetriesOnceWithNewToken()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.TechnicianProfile();
        harness.SetStoredSession(TestData.Session(profile, "old-access", "old-refresh"));
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "new-access", "new-refresh")));
            }

            var authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(authorization == "Bearer new-access"
                ? TestResponses.Json(HttpStatusCode.OK, new[] { TestData.TicketSummary() })
                : TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var tickets = await harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null);

        Assert.Single(tickets);
        Assert.Equal(3, harness.Http.Requests.Count);
        Assert.Equal("Bearer old-access", harness.Http.Requests[0].Authorization);
        Assert.Equal("api/auth/refresh", harness.Http.Requests[1].PathAndQuery);
        Assert.Equal("Bearer new-access", harness.Http.Requests[2].Authorization);
        Assert.Equal("new-refresh", (await harness.TokenStore.GetSessionAsync())?.RefreshToken);
    }

    [Fact]
    public async Task SendAsync_401AfterRefreshStillUnauthorized_RetriesOnceAndClearsSession()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.AdminProfile();
        harness.SetStoredSession(TestData.Session(profile, "old-access", "old-refresh"));
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "new-access", "new-refresh")));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null));

        Assert.True(exception.IsUnauthorized);
        Assert.Equal(3, harness.Http.Requests.Count);
        Assert.Equal(1, harness.Http.Requests.Count(item => item.PathAndQuery == "api/auth/refresh"));
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public async Task SendAsync_Concurrent401_CoalescesRefreshAndRetriesEachOnce()
    {
        var harness = new WebServiceHarness();
        var profile = TestData.AdminProfile();
        harness.SetStoredSession(TestData.Session(profile, "old-access", "old-refresh"));
        var refreshStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refreshCalls = 0;
        var unauthorizedCalls = 0;
        var bothUnauthorized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        harness.Http.Handler = async (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                Interlocked.Increment(ref refreshCalls);
                refreshStarted.TrySetResult();
                await releaseRefresh.Task;
                return TestResponses.Json(
                    HttpStatusCode.OK,
                    TestData.AuthResponse(profile, "new-access", "new-refresh"));
            }

            if (request.Headers.Authorization?.ToString() == "Bearer old-access")
            {
                if (Interlocked.Increment(ref unauthorizedCalls) == 2)
                {
                    bothUnauthorized.TrySetResult();
                }

                return TestResponses.Empty(HttpStatusCode.Unauthorized);
            }

            return TestResponses.Json(HttpStatusCode.OK, new[] { TestData.TicketSummary() });
        };

        var first = harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null);
        await refreshStarted.Task;
        var second = harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null);
        await bothUnauthorized.Task.WaitAsync(TimeSpan.FromSeconds(5));
        releaseRefresh.SetResult();

        var results = await Task.WhenAll(first, second);

        Assert.All(results, tickets => Assert.Single(tickets));
        Assert.Equal(1, refreshCalls);
        Assert.Equal(2, unauthorizedCalls);
        Assert.Equal(5, harness.Http.Requests.Count);
        Assert.Equal(2, harness.Http.Requests.Count(item => item.Authorization == "Bearer new-access"));
    }

    [Fact]
    public async Task SendAsync_NetworkErrorDuringRefresh_ThrowsTransientErrorAndKeepsSession()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token"));
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.Contains("Impossibile rinnovare la sessione", exception.Message);
        Assert.DoesNotContain("secret-access-token", exception.Message);
        Assert.DoesNotContain("secret-refresh-token", exception.Message);
        Assert.NotNull(await harness.TokenStore.GetSessionAsync());
        Assert.False(harness.AuthenticationStateProvider.SessionExpired);
    }

    [Fact]
    public async Task SendAsync_RefreshRejected_ClearsSessionAndThrowsUnauthorizedWithoutTokens()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token"));
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => harness.HelpdeskApiClient.GetTicketsAsync(null, null, false, null));

        Assert.True(exception.IsUnauthorized);
        Assert.DoesNotContain("secret-access-token", exception.Message);
        Assert.DoesNotContain("secret-refresh-token", exception.Message);
        Assert.DoesNotContain("secret-access-token", ApiErrorText.Describe(exception));
        Assert.DoesNotContain("secret-refresh-token", ApiErrorText.Describe(exception));
        Assert.Null(await harness.TokenStore.GetSessionAsync());
    }

    [Fact]
    public void ApiErrorText_Describe_DoesNotLeakTokensFromTransportMessage()
    {
        var exception = new HttpRequestException("Bearer secret-access-token refresh=secret-refresh-token");

        var message = ApiErrorText.Describe(exception);

        Assert.DoesNotContain("secret-access-token", message);
        Assert.DoesNotContain("secret-refresh-token", message);
    }

    [Fact]
    public async Task CreateTicketAsync_ValidationProblem_ExposesFieldErrors()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.EndUserProfile()));
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Problem(
            HttpStatusCode.BadRequest,
            title: "Validation failed",
            errors: new Dictionary<string, string[]>
            {
                ["Title"] = ["Il titolo è obbligatorio."],
                ["Priority"] = ["Priorità non valida."]
            }));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => harness.HelpdeskApiClient.CreateTicketAsync("", "descrizione", TicketPriority.Low));

        Assert.Equal(["Il titolo è obbligatorio."], exception.ErrorsFor("title"));
        Assert.Equal(["Priorità non valida."], exception.ErrorsFor("Priority"));
        Assert.Contains("Il titolo è obbligatorio.", ApiErrorText.Describe(exception));
    }

    [Fact]
    public async Task CreateUserAsync_PostsAdminPayloadAndReturnsCreatedUser()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.AdminProfile(), accessToken: "admin-token"));
        var created = new UserSummary(
            TestData.TechnicianId,
            "nuovo@example.com",
            "Nuovo",
            "Tecnico",
            "QA",
            [AppRoles.Technician]);
        harness.Http.Handler = (request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("api/users", request.ApiPath());
            Assert.Equal("Bearer admin-token", request.Headers.Authorization?.ToString());
            return Task.FromResult(TestResponses.Json(HttpStatusCode.Created, created));
        };

        var result = await harness.HelpdeskApiClient.CreateUserAsync(new CreateUserRequest(
            "nuovo@example.com",
            "Nuova123!",
            "Nuovo",
            "Tecnico",
            "QA",
            AppRoles.Technician));

        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Email, result.Email);
        Assert.Equal([AppRoles.Technician], result.Roles);
        var request = Assert.Single(harness.Http.Requests);
        var body = request.Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("nuovo@example.com", document.RootElement.GetProperty("email").GetString());
        Assert.Equal("Nuova123!", document.RootElement.GetProperty("password").GetString());
        Assert.Equal("Tecnico", document.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task GetAuditEventsAsync_SerializesNumericFiltersAndPaging()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(TestData.AdminProfile()));
        harness.Http.Handler = (_, _) => Task.FromResult(TestResponses.Json(
            HttpStatusCode.OK,
            new AuditEventPage([], 2, 10, 0)));
        var resourceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        await harness.HelpdeskApiClient.GetAuditEventsAsync(
            AuditAction.LoginFailed,
            AuditResourceType.Authentication,
            null,
            resourceId,
            null,
            null,
            page: 2,
            pageSize: 10);

        var request = Assert.Single(harness.Http.Requests);
        Assert.Contains("page=2", request.PathAndQuery);
        Assert.Contains("pageSize=10", request.PathAndQuery);
        Assert.Contains("action=9", request.PathAndQuery);
        Assert.Contains("resourceType=3", request.PathAndQuery);
        Assert.Contains($"resourceId={resourceId}", request.PathAndQuery);
    }

    [Fact]
    public async Task UploadTicketAttachmentAsync_TransientRefreshFailure_DoesNotLeakTokens()
    {
        var harness = new WebServiceHarness();
        harness.SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token"));
        harness.Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                return Task.FromResult(TestResponses.Problem(
                    HttpStatusCode.BadRequest,
                    detail: "Refresh non valido per secret-refresh-token"));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            harness.HelpdeskApiClient.UploadTicketAttachmentAsync(
                TestData.TicketId,
                "test.txt",
                "text/plain",
                () => new MemoryStream([1, 2, 3])));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.DoesNotContain("secret-access-token", exception.Message);
        Assert.DoesNotContain("secret-refresh-token", exception.Message);
        Assert.DoesNotContain("secret-access-token", ApiErrorText.Describe(exception));
        Assert.DoesNotContain("secret-refresh-token", ApiErrorText.Describe(exception));
    }
}
