using QuotesApi.Time;

namespace Quotes.Tests.Integration.Infrastructure;

// Same shape as the unit-test fake: the test sets the time it wants, and can move it forward.
public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}
