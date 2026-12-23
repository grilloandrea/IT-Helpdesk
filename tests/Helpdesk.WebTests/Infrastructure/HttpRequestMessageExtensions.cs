namespace Helpdesk.WebTests.Infrastructure;

public static class HttpRequestMessageExtensions
{
    public static string ApiPath(this HttpRequestMessage request)
        => request.RequestUri?.PathAndQuery.TrimStart('/') ?? string.Empty;
}
