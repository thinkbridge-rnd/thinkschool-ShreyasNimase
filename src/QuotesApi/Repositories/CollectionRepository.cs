using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class CollectionRepository(QuoteDbContext db) : ICollectionRepository
{
    public Task<Collection?> GetByIdAsync(int id, CancellationToken ct) =>
        db.Collections.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(Collection collection, CancellationToken ct)
    {
        db.Collections.Add(collection);
        await db.SaveChangesAsync(ct);
    }

    public Task UpdateAsync(Collection collection, CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task DeleteAsync(Collection collection, CancellationToken ct)
    {
        db.Collections.Remove(collection);
        await db.SaveChangesAsync(ct);
    }
}
