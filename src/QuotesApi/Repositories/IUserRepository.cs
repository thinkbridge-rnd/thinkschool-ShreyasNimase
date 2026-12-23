using QuotesApi.Models;

namespace QuotesApi.Repositories;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);
    Task<User?> FindByEntraObjectIdAsync(Guid entraObjectId, CancellationToken ct);
    Task<User> GetOrAddEntraUserAsync(User candidate, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
