namespace Quotes.Tests.Unit.TestDoubles;

// Keeps what was sent, because the forwarder disposes the request before a test can read it.
public sealed class RecordingHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
{
    public int Calls { get; private set; }
    public HttpMethod? Method { get; private set; }
    public Uri? Uri { get; private set; }
    public string? Authorization { get; private set; }
    public string? Body { get; private set; }
    public string? ContentType { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        Method = request.Method;
        Uri = request.RequestUri;
        Authorization = request.Headers.Authorization?.ToString();
        ContentType = request.Content?.Headers.ContentType?.ToString();
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return respond();
    }
}
