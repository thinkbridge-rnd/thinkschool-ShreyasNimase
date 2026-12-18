using Microsoft.Extensions.Options;

namespace Quotes.Tests.Unit.TestDoubles;

public sealed class FakeOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = value;
    public T Get(string? name) => CurrentValue;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

public sealed class FakeOptionsSnapshot<T>(T value) : IOptionsSnapshot<T> where T : class
{
    public T Value { get; } = value;
    public T Get(string? name) => Value;
}
