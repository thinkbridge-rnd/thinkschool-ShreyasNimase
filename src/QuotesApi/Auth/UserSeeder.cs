using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Time;

namespace QuotesApi.Auth;

public static class UserSeeder
{
    public static async Task SeedAsync(QuoteDbContext db, IConfiguration config, ILogger logger, IClock clock,
        CancellationToken ct = default)
    {
        var email = config["SeedUser:Email"];
        var password = config["SeedUser:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SeedUser:Email / SeedUser:Password not set; no login user seeded.");
            return;
        }

        var normalized = User.NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.Email == normalized, ct))
            return;

        var user = User.Create(normalized, BCrypt.Net.BCrypt.HashPassword(password), clock.UtcNow);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded login user {Email}.", normalized);
    }
}
