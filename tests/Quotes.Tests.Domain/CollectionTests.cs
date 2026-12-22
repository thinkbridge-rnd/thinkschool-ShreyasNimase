using QuotesApi.Models;

namespace Quotes.Tests.Domain;

public class CollectionTests
{
    private static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    private static Collection NewCollection() => new("My favourites", "owner-1");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_name_throws(string? name) =>
        Assert.Throws<DomainException>(() => new Collection(name, "owner-1"));

    [Theory]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    public void Name_shorter_than_3_chars_throws(string name)
    {
        var ex = Assert.Throws<DomainException>(() => new Collection(name, "owner-1"));

        Assert.Contains("3", ex.Message);
    }

    [Fact]
    public void Name_longer_than_80_chars_throws()
    {
        var ex = Assert.Throws<DomainException>(() => new Collection(new string('a', 81), "owner-1"));

        Assert.Contains("80", ex.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankOwner_ThrowsDomainException(string? ownerId)
    {
        // Arrange
        const string name = "My favourites";

        // Act
        var ex = Assert.Throws<DomainException>(() => new Collection(name, ownerId));

        // Assert
        Assert.Equal("OwnerId is required.", ex.Message);
    }

    [Fact]
    public void Adding_51st_item_throws()
    {
        var collection = NewCollection();
        for (var id = 1; id <= 50; id++) collection.AddItem(id, _now);

        Assert.Throws<DomainException>(() => collection.AddItem(51, _now));
    }

    [Fact]
    public void Duplicate_quote_id_throws()
    {
        var collection = NewCollection();
        collection.AddItem(1, _now);

        Assert.Throws<DomainException>(() => collection.AddItem(1, _now));
    }

    [Fact]
    public void Removing_nonexistent_item_throws()
    {
        var collection = NewCollection();

        Assert.Throws<DomainException>(() => collection.RemoveItem(99));
    }

    [Fact]
    public void Adding_then_removing_leaves_zero_items()
    {
        var collection = NewCollection();
        collection.AddItem(1, _now);

        collection.RemoveItem(1);

        Assert.Empty(collection.Items);
    }

    [Fact]
    public void AddItem_NewQuote_IncrementsVersion()
    {
        // Arrange
        var collection = NewCollection();

        // Act
        collection.AddItem(1, _now);

        // Assert
        Assert.Equal(1, collection.Version);
    }

    [Fact]
    public void RemoveItem_ExistingQuote_IncrementsVersion()
    {
        // Arrange
        var collection = NewCollection();
        collection.AddItem(1, _now);

        // Act
        collection.RemoveItem(1);

        // Assert
        Assert.Equal(2, collection.Version);
    }
}
