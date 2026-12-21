namespace Launcher.Infrastructure;

internal static class SharedHttpClient
{
    internal static HttpClient Instance { get; } = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    });

    internal static HttpRequestMessage CreateUpdateRequest(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Launcher-UpdateClient");
        return request;
    }
}
