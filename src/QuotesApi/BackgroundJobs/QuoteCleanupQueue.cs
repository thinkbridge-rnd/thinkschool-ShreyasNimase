using System.Threading.Channels;

namespace QuotesApi.BackgroundJobs;

public interface IQuoteCleanupQueue
{
    int Count { get; }
    bool TryEnqueue(int quoteId);
    IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct);
    void Complete();
}

public sealed class QuoteCleanupQueue : IQuoteCleanupQueue
{
    private const int _capacity = 100;

    // Wait makes TryWrite return false when full; the Drop modes return true and lose the item.
    private readonly Channel<int> _channel = Channel.CreateBounded<int>(
        new BoundedChannelOptions(_capacity) { FullMode = BoundedChannelFullMode.Wait });

    public int Count => _channel.Reader.Count;

    public bool TryEnqueue(int quoteId) => _channel.Writer.TryWrite(quoteId);

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);

    public void Complete() => _channel.Writer.TryComplete();
}
