using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class CollectionRepository(QuoteDbContext db) : ICollectionRepository
{
    public Task<Collection?> GetByIdAsync(int id, CancellationToken ct) =>
        db.Collections.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Collection>> GetByOwnerAsync(Guid ownerId, CancellationToken ct) =>
        await db.Collections.AsNoTracking()
            .Where(c => c.OwnerId == ownerId)
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Collection>> GetContainingQuoteAsync(int quoteId, CancellationToken ct) =>
        await db.Collections.Where(c => c.Items.Any(i => i.QuoteId == quoteId)).ToListAsync(ct);

    public async Task AddAsync(Collection collection, CancellationToken ct)
    {
        db.Collections.Add(collection);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Collection collection, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // A duplicate item fails on the primary key before the version check, so look at the version.
            var stored = await db.Collections.AsNoTracking()
                .Where(c => c.Id == collection.Id).Select(c => c.Version).SingleOrDefaultAsync(ct);
            if (stored == db.Entry(collection).Property(c => c.Version).OriginalValue)
                throw;

            throw new DbUpdateConcurrencyException("Collection changed by another request.", ex);
        }
    }

    public async Task DeleteAsync(Collection collection, CancellationToken ct)
    {
        db.Collections.Remove(collection);
        await db.SaveChangesAsync(ct);
    }
}
