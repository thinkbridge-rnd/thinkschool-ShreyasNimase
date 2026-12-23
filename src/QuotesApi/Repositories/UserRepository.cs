using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class UserRepository(QuoteDbContext db) : IUserRepository
{
    public Task<User?> FindByEmailAsync(string email, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

    public Task<User?> FindByEntraObjectIdAsync(Guid entraObjectId, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(u => u.EntraObjectId == entraObjectId, ct);

    public async Task<User> GetOrAddEntraUserAsync(User candidate, CancellationToken ct)
    {
        db.Users.Add(candidate);
        try
        {
            await db.SaveChangesAsync(ct);
            return candidate;
        }
        catch (DbUpdateException)
        {
            // Two first requests can arrive together; the unique index lets only one insert.
            db.Entry(candidate).State = EntityState.Detached;
            var existing = await db.Users.SingleOrDefaultAsync(u => u.EntraObjectId == candidate.EntraObjectId, ct);
            if (existing is null)
                throw;

            return existing;
        }
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
