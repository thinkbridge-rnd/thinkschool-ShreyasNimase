using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Messaging;
using QuotesApi.Models;
using QuotesApi.Time;

namespace QuotesApi.Repositories;

public class QuoteRepository(QuoteDbContext db, IClock clock, ILogger<QuoteRepository> logger) : IQuoteRepository
{
    public Task<(IReadOnlyList<Quote> Items, int Total)> GetPageAsync(
        string? search, int page, int size, CancellationToken ct) =>
        ReadPageAsync(db.Quotes, search, page, size, ct);

    public Task<(IReadOnlyList<Quote> Items, int Total)> GetPageByOwnerAsync(
        Guid ownerId, string? search, int page, int size, CancellationToken ct) =>
        ReadPageAsync(db.Quotes.Where(q => q.OwnerId == ownerId), search, page, size, ct);

    private async Task<(IReadOnlyList<Quote> Items, int Total)> ReadPageAsync(
        IQueryable<Quote> source, string? search, int page, int size, CancellationToken ct)
    {
        logger.LogInformation("Fetching quotes page {Page} with size {Size}, search length {SearchLength}",
            page, size, search?.Length ?? 0);

        var query = source.AsNoTracking();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{EscapeLike(search)}%";
            query = query.Where(q => EF.Functions.Like(q.Author, pattern, "\\")
                || EF.Functions.Like(q.Text, pattern, "\\"));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);
        return (items, total);
    }

    private static string EscapeLike(string term) =>
        term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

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
        db.OutboxMessages.Add(new OutboxMessage
        {
            MessageId = $"quote-deleted-{id}",
            Type = nameof(QuoteDeleted),
            Payload = JsonSerializer.Serialize(new QuoteDeleted(id)),
            CreatedAtUtc = clock.UtcNow.UtcDateTime
        });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Soft-deleted quote {QuoteId}", id);
        return true;
    }
}
