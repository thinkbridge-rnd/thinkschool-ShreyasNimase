using QuotesApi.Models;

namespace Quotes.Tests.Unit.Models;

public class QuoteTests
{
    private static readonly DateTime _createdAt = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_ValidInput_ReturnsTrimmedQuoteWithTimestampAndOwner()
    {
        // Arrange
        var author = "  Ada Lovelace  ";
        var text = "  That brain of mine is something more than merely mortal.  ";

        // Act
        var result = Quote.Create(author, text, _createdAt, "user-1");

        // Assert
        result.Error.Should().BeNull();
        result.Quote.Should().NotBeNull();
        result.Quote!.Author.Should().Be("Ada Lovelace");
        result.Quote.Text.Should().Be("That brain of mine is something more than merely mortal.");
        result.Quote.CreatedAtUtc.Should().Be(_createdAt);
        result.Quote.OwnerId.Should().Be("user-1");
        result.Quote.IsDeleted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyAuthor_ReturnsError(string? author)
    {
        // Arrange
        var text = "Some text";

        // Act
        var result = Quote.Create(author, text, _createdAt, "user-1");

        // Assert
        result.Quote.Should().BeNull();
        result.Error.Should().Be("Author must be 1 to 200 characters.");
    }

    [Fact]
    public void Create_AuthorOf201Chars_ReturnsError()
    {
        // Arrange
        var author = new string('a', Quote.MaxAuthorLength + 1);

        // Act
        var result = Quote.Create(author, "Some text", _createdAt, "user-1");

        // Assert
        result.Quote.Should().BeNull();
        result.Error.Should().Be("Author must be 1 to 200 characters.");
    }

    [Fact]
    public void Create_AuthorOfExactly200Chars_Succeeds()
    {
        // Arrange
        var author = new string('a', Quote.MaxAuthorLength);

        // Act
        var result = Quote.Create(author, "Some text", _createdAt, "user-1");

        // Assert
        result.Error.Should().BeNull();
        result.Quote!.Author.Should().HaveLength(Quote.MaxAuthorLength);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyText_ReturnsError(string? text)
    {
        // Arrange
        var author = "Ada Lovelace";

        // Act
        var result = Quote.Create(author, text, _createdAt, "user-1");

        // Assert
        result.Quote.Should().BeNull();
        result.Error.Should().Be("Text must be 1 to 1000 characters.");
    }

    [Fact]
    public void Create_TextOf1001Chars_ReturnsError()
    {
        // Arrange
        var text = new string('t', Quote.MaxTextLength + 1);

        // Act
        var result = Quote.Create("Ada Lovelace", text, _createdAt, "user-1");

        // Assert
        result.Quote.Should().BeNull();
        result.Error.Should().Be("Text must be 1 to 1000 characters.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyOwnerId_ReturnsError(string? ownerId)
    {
        // Arrange
        var author = "Ada Lovelace";
        var text = "Some text";

        // Act
        var result = Quote.Create(author, text, _createdAt, ownerId);

        // Assert
        result.Quote.Should().BeNull();
        result.Error.Should().Be("OwnerId is required.");
    }

    [Fact]
    public void Create_AuthorAndTextBothEmpty_ReturnsAuthorErrorFirst()
    {
        // Arrange
        var author = "";
        var text = "";

        // Act
        var result = Quote.Create(author, text, _createdAt, "user-1");

        // Assert
        result.Error.Should().Be("Author must be 1 to 200 characters.");
    }

    [Fact]
    public void Delete_AlreadyDeletedQuote_ThrowsDomainException()
    {
        // Arrange
        var quote = Quote.Create("Ada Lovelace", "Some text", _createdAt, "user-1").Quote!;
        quote.Delete();

        // Act
        var act = () => quote.Delete();

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*already deleted*");
    }
}
