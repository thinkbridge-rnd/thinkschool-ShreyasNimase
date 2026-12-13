using FluentAssertions;
using QuotesApi.Models;

namespace QuotesApi.Tests.Domain;

public class CollectionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private static Collection NewCollection() => new("My favourites", "owner-1");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_name_throws(string? name)
    {
        Action act = () => new Collection(name, "owner-1");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Name_longer_than_80_chars_throws()
    {
        Action act = () => new Collection(new string('a', 81), "owner-1");

        act.Should().Throw<DomainException>().WithMessage("*80*");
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
        Action act = () => new Collection(name, ownerId);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("OwnerId is required.");
    }

    [Fact]
    public void Adding_51st_item_throws()
    {
        var collection = NewCollection();
        for (var id = 1; id <= 50; id++) collection.AddItem(id, Now);

        Action act = () => collection.AddItem(51, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Duplicate_quote_id_throws()
    {
        var collection = NewCollection();
        collection.AddItem(1, Now);

        Action act = () => collection.AddItem(1, Now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Removing_nonexistent_item_throws()
    {
        var collection = NewCollection();

        Action act = () => collection.RemoveItem(99);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Adding_then_removing_leaves_zero_items()
    {
        var collection = NewCollection();
        collection.AddItem(1, Now);

        collection.RemoveItem(1);

        collection.Items.Should().BeEmpty();
    }
}