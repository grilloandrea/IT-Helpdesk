using System.Net;
using System.Net.Http.Json;
using Helpdesk.IntegrationTests.Infrastructure;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class HealthEndpointTests(IntegrationTestHost host)
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        using var client = host.Factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.NotNull(payload);
        Assert.Equal("ok", payload!.Status);
    }

    private sealed record HealthResponse(string Status);
}
