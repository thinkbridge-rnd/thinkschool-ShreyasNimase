using QuotesApi.Dtos;

namespace QuotesApi.Validation;

public interface IQuoteValidator
{
    Dictionary<string, string[]> Validate(CreateQuoteRequest request);
}

public sealed class QuoteValidator : IQuoteValidator
{
    public Dictionary<string, string[]> Validate(CreateQuoteRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Author))
            errors["author"] = ["Author is required."];
        else if (request.Author.Trim().Length > 100)
            errors["author"] = ["Author must be 100 characters or fewer."];

        if (string.IsNullOrWhiteSpace(request.Text))
            errors["text"] = ["Text is required."];
        else if (request.Text.Trim().Length > 1000)
            errors["text"] = ["Text must be 1000 characters or fewer."];

        return errors;
    }
}