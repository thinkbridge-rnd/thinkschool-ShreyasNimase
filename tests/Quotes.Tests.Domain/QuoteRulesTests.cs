using QuotesApi.Models;

namespace Quotes.Tests.Domain;

public class QuoteRulesTests
{
    private static readonly DateTime _now = DateTime.UnixEpoch;
    private const string _owner = "user-1";

    private static Quote NewQuote() => Quote.Create("Ada", "Hello", _now, _owner).Quote!;

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_text_returns_error(string? text)
    {
        var result = Quote.Create("Ada", text, _now, _owner);

        Assert.Null(result.Quote);
        Assert.Contains("Text", result.Error);
    }

    [Fact]
    public void Text_longer_than_1000_chars_returns_error()
    {
        var result = Quote.Create("Ada", new string('a', 1001), _now, _owner);

        Assert.Null(result.Quote);
        Assert.Contains("1000", result.Error);
    }

    [Fact]
    public void Text_of_exactly_1000_chars_is_allowed()
    {
        var result = Quote.Create("Ada", new string('a', 1000), _now, _owner);

        Assert.Null(result.Error);
        Assert.Equal(1000, result.Quote!.Text.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_author_returns_error(string? author)
    {
        var result = Quote.Create(author, "Hello", _now, _owner);

        Assert.Null(result.Quote);
        Assert.Contains("Author", result.Error);
    }

    [Fact]
    public void Author_longer_than_200_chars_returns_error()
    {
        var result = Quote.Create(new string('a', 201), "Hello", _now, _owner);

        Assert.Null(result.Quote);
        Assert.Contains("200", result.Error);
    }

    [Fact]
    public void Author_of_exactly_200_chars_is_allowed()
    {
        // The old validator capped Author at 100, so this would have been rejected.
        var result = Quote.Create(new string('a', 200), "Hello", _now, _owner);

        Assert.Null(result.Error);
        Assert.Equal(200, result.Quote!.Author.Length);
    }

    [Fact]
    public void Create_trims_author_and_text_and_stamps_time()
    {
        var result = Quote.Create("  Ada  ", "  Hello  ", _now, _owner);

        Assert.Equal("Ada", result.Quote!.Author);
        Assert.Equal("Hello", result.Quote.Text);
        Assert.Equal(_now, result.Quote.CreatedAtUtc);
        Assert.Equal(_owner, result.Quote.OwnerId);
        Assert.False(result.Quote.IsDeleted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Missing_owner_returns_error(string? ownerId)
    {
        var result = Quote.Create("Ada", "Hello", _now, ownerId);

        Assert.Null(result.Quote);
        Assert.Contains("OwnerId", result.Error);
    }

    [Fact]
    public void Delete_marks_quote_as_deleted()
    {
        var quote = NewQuote();

        quote.Delete();

        Assert.True(quote.IsDeleted);
    }

    [Fact]
    public void Deleting_twice_throws()
    {
        var quote = NewQuote();
        quote.Delete();

        Assert.Throws<DomainException>(() => quote.Delete());
    }
}
