using OrdersApi.Models;

namespace OrdersApi.Repositories;

public interface IOrderRepository
{
    /// <summary>Loads the products with the given IDs in one query. Returned products are tracked.</summary>
    Task<IReadOnlyDictionary<int, Product>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken);

    Task<bool> CustomerHasOrdersAsync(string customerEmail, CancellationToken cancellationToken);

    void Add(Order order);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
