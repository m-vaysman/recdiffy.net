using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace RecDiffy.ThirteenF.Tests;

internal sealed class FakeSecMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    private readonly ConcurrentQueue<(Uri Uri, string UserAgent)> _requests = new();

    public IReadOnlyCollection<(Uri Uri, string UserAgent)> Requests => _requests;

    public int CountFor(string pathSubstring) =>
        _requests.Count(item => item.Uri.AbsoluteUri.Contains(pathSubstring, StringComparison.Ordinal));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var userAgent = request.Headers.UserAgent.ToString();
        _requests.Enqueue((request.RequestUri!, userAgent));
        return responder(request, cancellationToken);
    }

    public static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)),
        };

    public static HttpResponseMessage Xml(string xml) =>
        new(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(xml)),
        };

    public static HttpResponseMessage Bytes(byte[] bytes) =>
        new(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes),
        };

    public static HttpResponseMessage Status(HttpStatusCode statusCode) =>
        new(statusCode)
        {
            Content = new ByteArrayContent([]),
        };
}
