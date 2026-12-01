using System.Net;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class CorsEndpointTests(IntegrationTestHost host)
{
    private const string FrontendOrigin = "http://localhost:5254";

    [Fact]
    public async Task Cors_PreflightFromFrontendOrigin_IsAllowed()
    {
        using var client = host.Factory.CreateClient();
        using var request = CreatePreflightRequest(FrontendOrigin);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Contains(FrontendOrigin, origins);
    }

    [Fact]
    public async Task Cors_PreflightFromUnknownOrigin_DoesNotReturnAllowOrigin()
    {
        using var client = host.Factory.CreateClient();
        using var request = CreatePreflightRequest("http://unknown.example");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage CreatePreflightRequest(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");
        return request;
    }
}
