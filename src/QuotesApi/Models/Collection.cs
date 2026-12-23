namespace QuotesApi.Models;

public sealed class Collection
{
    private const int _maxItems = 50;
    private readonly List<CollectionItem> _items = [];

    private Collection() { }

    public Collection(string? name, Guid? ownerId)
    {
        name = name?.Trim() ?? "";
        if (name.Length < 3 || name.Length > 80)
            throw new DomainException("Name must be 3 to 80 characters.", "name");
        if (ownerId is not { } owner || owner == Guid.Empty)
            throw new DomainException("OwnerId is required.");

        Name = name;
        OwnerId = owner;
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public Guid OwnerId { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyList<CollectionItem> Items => _items.AsReadOnly();

    public void AddItem(int quoteId, DateTimeOffset addedAt)
    {
        if (_items.Any(i => i.QuoteId == quoteId))
            throw new DomainException($"Quote {quoteId} is already in this collection.");
        if (_items.Count >= _maxItems)
            throw new DomainException($"A collection can hold at most {_maxItems} quotes.");

        _items.Add(new CollectionItem(quoteId, addedAt.UtcDateTime));
        Version++;
    }

    public void RemoveItem(int quoteId)
    {
        if (_items.RemoveAll(i => i.QuoteId == quoteId) == 0)
            throw new DomainException($"Quote {quoteId} is not in this collection.");
        Version++;
    }
}
