using FluentAssertions;
using QuotesApi.Models;

namespace QuotesApi.Tests.Domain;

public class QuoteTests
{
    private static readonly DateTime Now = DateTime.UnixEpoch;

    private static Quote NewQuote() => Quote.Create("Ada", "Hello", Now).Quote!;

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_text_returns_error(string? text)
    {
        var result = Quote.Create("Ada", text, Now);

        result.Quote.Should().BeNull();
        result.Error.Should().Contain("Text");
    }

    [Fact]
    public void Text_longer_than_1000_chars_returns_error()
    {
        var result = Quote.Create("Ada", new string('a', 1001), Now);

        result.Quote.Should().BeNull();
        result.Error.Should().Contain("1000");
    }

    [Fact]
    public void Text_of_exactly_1000_chars_is_allowed()
    {
        var result = Quote.Create("Ada", new string('a', 1000), Now);

        result.Error.Should().BeNull();
        result.Quote!.Text.Should().HaveLength(1000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_author_returns_error(string? author)
    {
        var result = Quote.Create(author, "Hello", Now);

        result.Quote.Should().BeNull();
        result.Error.Should().Contain("Author");
    }

    [Fact]
    public void Author_longer_than_200_chars_returns_error()
    {
        var result = Quote.Create(new string('a', 201), "Hello", Now);

        result.Quote.Should().BeNull();
        result.Error.Should().Contain("200");
    }

    [Fact]
    public void Author_of_exactly_200_chars_is_allowed()
    {
        // The old validator capped Author at 100, so this would have been rejected.
        var result = Quote.Create(new string('a', 200), "Hello", Now);

        result.Error.Should().BeNull();
        result.Quote!.Author.Should().HaveLength(200);
    }

    [Fact]
    public void Create_trims_author_and_text_and_stamps_time()
    {
        var result = Quote.Create("  Ada  ", "  Hello  ", Now);

        result.Quote!.Author.Should().Be("Ada");
        result.Quote.Text.Should().Be("Hello");
        result.Quote.CreatedAtUtc.Should().Be(Now);
        result.Quote.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void Delete_marks_quote_as_deleted()
    {
        var quote = NewQuote();

        quote.Delete();

        quote.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public void Deleting_twice_throws()
    {
        var quote = NewQuote();
        quote.Delete();

        Action act = () => quote.Delete();

        act.Should().Throw<DomainException>();
    }
}
