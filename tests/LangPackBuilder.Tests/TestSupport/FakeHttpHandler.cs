using System.Net;

namespace LangPackBuilder.Tests.TestSupport;

/// <summary>Serves fixed bodies by URL instead of the network, and records every request. Unknown URLs answer 404.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Dictionary<string, byte[]> _bodies = new(StringComparer.Ordinal);
    private readonly List<string> _requests = [];

    public IReadOnlyList<string> Requests => _requests;

    public FakeHttpHandler Serve(string url, byte[] body)
    {
        _bodies[url] = body;
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string url = request.RequestUri!.AbsoluteUri;
        _requests.Add(url);
        HttpResponseMessage response = _bodies.TryGetValue(url, out byte[]? body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        response.RequestMessage = request;
        return Task.FromResult(response);
    }
}
