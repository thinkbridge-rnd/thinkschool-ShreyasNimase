namespace QuotesApi.Repositories;

public static class CollectionRepositoryExtensions
{
    public static async Task<int> RemoveQuoteAsync(
        this ICollectionRepository repository, int quoteId, CancellationToken ct)
    {
        var collections = await repository.GetContainingQuoteAsync(quoteId, ct);

        foreach (var collection in collections)
        {
            collection.RemoveItem(quoteId);
            await repository.UpdateAsync(collection, ct);
        }

        return collections.Count;
    }
}
