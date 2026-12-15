namespace QuotesApi.Models;

// Field is set when the rule is about one input field (bad input), so the API can answer with a
// ValidationProblemDetails that names it. Leave it null for state conflicts (e.g. "already in this collection").
public class DomainException(string message, string? field = null) : Exception(message)
{
    public string? Field { get; } = field;
}
