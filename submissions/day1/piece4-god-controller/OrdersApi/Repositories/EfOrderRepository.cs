using Microsoft.EntityFrameworkCore;
using OrdersApi.Data;
using OrdersApi.Models;

namespace OrdersApi.Repositories;

public sealed class EfOrderRepository(AppDbContext db) : IOrderRepository
{
    public async Task<IReadOnlyDictionary<int, Product>> GetProductsAsync(
        IReadOnlyCollection<int> productIds, CancellationToken cancellationToken) =>
        await db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

    public Task<bool> CustomerHasOrdersAsync(string customerEmail, CancellationToken cancellationToken) =>
        db.Orders.AnyAsync(o => o.CustomerEmail == customerEmail, cancellationToken);

    public void Add(Order order) => db.Orders.Add(order);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
