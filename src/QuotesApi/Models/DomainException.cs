namespace QuotesApi.Models;

// Field is set only for bad input, so the API answers with a ValidationProblemDetails; null for state conflicts.
public class DomainException(string message, string? field = null) : Exception(message)
{
    public string? Field { get; } = field;
}
