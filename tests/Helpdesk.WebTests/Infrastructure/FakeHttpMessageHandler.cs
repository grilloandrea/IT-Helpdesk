using System.Net;
using System.Net.Http.Json;
using Helpdesk.Web.Models;

namespace Helpdesk.WebTests.Infrastructure;

public sealed record RecordedRequest(
    string Method,
    string PathAndQuery,
    string? Authorization,
    string? ContentType,
    string? Body);

public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly List<RecordedRequest> _requests = [];
    private readonly object _sync = new();

    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Handler { get; set; } =
        (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_sync)
            {
                return _requests.ToArray();
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = await ReadBodyAsync(request, cancellationToken);
        var recorded = new RecordedRequest(
            request.Method.Method,
            request.ApiPath(),
            request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.MediaType,
            body);

        lock (_sync)
        {
            _requests.Add(recorded);
        }

        return await Handler(request, cancellationToken);
    }

    private static async Task<string?> ReadBodyAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Content is null)
        {
            return null;
        }

        var mediaType = request.Content.Headers.ContentType?.MediaType;
        if (mediaType is "application/json" or "text/json")
        {
            return await request.Content.ReadAsStringAsync(cancellationToken);
        }

        return null;
    }
}

public static class TestResponses
{
    public static HttpResponseMessage Json(HttpStatusCode statusCode, object payload)
        => new(statusCode)
        {
            Content = JsonContent.Create(payload)
        };

    public static HttpResponseMessage Problem(
        HttpStatusCode statusCode,
        string? title = null,
        string? detail = null,
        Dictionary<string, string[]>? errors = null)
        => Json(statusCode, new ApiProblem(title, detail, (int)statusCode, errors));

    public static HttpResponseMessage Empty(HttpStatusCode statusCode) => new(statusCode);

    public static HttpResponseMessage Text(HttpStatusCode statusCode, string content)
        => new(statusCode)
        {
            Content = new StringContent(content)
        };
}
