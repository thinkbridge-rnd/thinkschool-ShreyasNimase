using QuotesApi.Time;

namespace Quotes.Tests.Shared;

// The one FakeClock for all test projects (linked in by Unit and Integration). A test sets the time
// it wants and can move it forward explicitly.
public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}
