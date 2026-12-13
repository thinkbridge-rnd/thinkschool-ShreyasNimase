using System.Net;

namespace Quotes.Tests.Unit.TestDoubles;

// Fake network: returns the given status codes in order, then repeats the last; counts calls.
public sealed class SequenceHandler(params HttpStatusCode[] statuses) : HttpMessageHandler
{
    private int _calls;
    public int Calls => _calls;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var i = Interlocked.Increment(ref _calls) - 1;
        return Task.FromResult(new HttpResponseMessage(statuses[Math.Min(i, statuses.Length - 1)]));
    }
}
