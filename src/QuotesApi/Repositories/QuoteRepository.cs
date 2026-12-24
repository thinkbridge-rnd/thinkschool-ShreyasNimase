using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class QuoteRepository(QuoteDbContext db, ILogger<QuoteRepository> logger) : IQuoteRepository
{
    public async Task<IReadOnlyList<Quote>> GetPageAsync(int page, int size, CancellationToken ct)
    {
        logger.LogInformation("Fetching quotes page {Page} with size {Size}", page, size);

        return await db.Quotes
            .AsNoTracking()
            .OrderByDescending(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);
    }

    public async Task<Quote?> GetByIdAsync(int id, CancellationToken ct) =>
        await db.Quotes.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);

    public async Task<IReadOnlyList<Quote>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct) =>
        await db.Quotes.AsNoTracking().Where(q => ids.Contains(q.Id)).ToListAsync(ct);

    public async Task<Quote> AddAsync(Quote quote, CancellationToken ct)
    {
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Created quote {QuoteId} by {Author}", quote.Id, quote.Author);
        return quote;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var quote = await db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            logger.LogWarning("Delete requested for missing quote {QuoteId}", id);
            return false;
        }

        quote.Delete();
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Soft-deleted quote {QuoteId}", id);
        return true;
    }
}
