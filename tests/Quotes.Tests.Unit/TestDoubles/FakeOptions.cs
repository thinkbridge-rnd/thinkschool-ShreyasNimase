using Microsoft.Extensions.Options;

namespace Quotes.Tests.Unit.TestDoubles;

// Hand-written fakes, like FakeClock. Options.Create only gives an IOptions<T>; services that
// take a monitor or a snapshot need these instead.

// A test sets CurrentValue to simulate "appsettings.json changed while the app was running".
public sealed class FakeOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = value;
    public T Get(string? name) => CurrentValue;
    public IDisposable? OnChange(Action<T, string?> listener) => null;   // no reload source in unit tests
}

// One fixed value, as one request would see it.
public sealed class FakeOptionsSnapshot<T>(T value) : IOptionsSnapshot<T> where T : class
{
    public T Value { get; } = value;
    public T Get(string? name) => Value;
}
