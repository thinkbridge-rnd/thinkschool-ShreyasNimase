using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Auth;

public static class UserSeeder
{
    // Creates one login user from configuration (user-secrets in development).
    // Safe to run on every startup: it does nothing if the user already exists.
    public static async Task SeedAsync(QuoteDbContext db, IConfiguration config, ILogger logger,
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

        var user = User.Create(normalized, BCrypt.Net.BCrypt.HashPassword(password));
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded login user {Email}.", normalized);   // never log the password
    }
}
