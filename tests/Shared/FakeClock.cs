using QuotesApi.Time;

namespace Quotes.Tests.Shared;

public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}
