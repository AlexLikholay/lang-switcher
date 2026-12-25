using System.Net;

namespace LangPackBuilder.Tests.TestSupport;

/// <summary>
/// Serves fixed bodies by URL instead of the network, and records every request. Unknown URLs answer 404. The first requests can be
/// made to fail: with a status, or with no answer at all (ticket 128).
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Dictionary<string, byte[]> _bodies = new(StringComparer.Ordinal);
    private readonly List<string> _requests = [];
    private readonly Queue<HttpStatusCode?> _failures = new();

    public IReadOnlyList<string> Requests => _requests;

    public FakeHttpHandler Serve(string url, byte[] body)
    {
        _bodies[url] = body;
        return this;
    }

    /// <summary>The next request fails with the status, or, where it is null, with no answer.</summary>
    public FakeHttpHandler FailNext(HttpStatusCode? status, int times = 1)
    {
        for (int i = 0; i < times; i++)
        {
            _failures.Enqueue(status);
        }

        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string url = request.RequestUri!.AbsoluteUri;
        _requests.Add(url);
        if (_failures.TryDequeue(out HttpStatusCode? failure))
        {
            return failure is { } status
                ? Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request })
                : Task.FromException<HttpResponseMessage>(new HttpRequestException("no answer"));
        }

        HttpResponseMessage response = _bodies.TryGetValue(url, out byte[]? body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
        response.RequestMessage = request;
        return Task.FromResult(response);
    }
}
