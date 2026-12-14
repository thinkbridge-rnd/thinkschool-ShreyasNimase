using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class QuoteRepository : IQuoteRepository
{
    private readonly QuoteDbContext _db;
    private readonly ILogger<QuoteRepository> _logger;

    public QuoteRepository(QuoteDbContext db, ILogger<QuoteRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Quote>> GetPageAsync(int page, int size, CancellationToken ct)
    {
        _logger.LogInformation("Fetching quotes page {Page} with size {Size}", page, size);

        return await _db.Quotes
            .AsNoTracking()
            .OrderBy(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);
    }

    public async Task<Quote?> GetByIdAsync(int id, CancellationToken ct)
    {
        return await _db.Quotes.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);
    }

    public async Task<IReadOnlyList<Quote>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        return await _db.Quotes.AsNoTracking().Where(q => ids.Contains(q.Id)).ToListAsync(ct);
    }

    public async Task<Quote> AddAsync(Quote quote, CancellationToken ct)
    {
        _db.Quotes.Add(quote);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created quote {QuoteId} by {Author}", quote.Id, quote.Author);
        return quote;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var quote = await _db.Quotes.FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quote is null)
        {
            _logger.LogWarning("Delete requested for missing quote {QuoteId}", id);
            return false;
        }

        quote.Delete();   // soft delete: the row stays, IsDeleted = true
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Soft-deleted quote {QuoteId}", id);
        return true;
    }
}