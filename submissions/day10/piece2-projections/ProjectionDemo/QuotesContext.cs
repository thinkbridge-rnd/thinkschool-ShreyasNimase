using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

public class QuoteBig
{
    public int QuoteId { get; set; }
    public int AuthorId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

// The small object used for the projection
public class QuoteDto
{
    public int QuoteId { get; set; }
    public string Text { get; set; } = "";
}

public class QuotesContext : DbContext
{
    private readonly string _connectionString;

    public QuotesContext(string connectionString)
    {
        _connectionString = connectionString;
    }

    public DbSet<QuoteBig> Quotes => Set<QuoteBig>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        options
            .UseSqlServer(_connectionString)
            .LogTo(
                Console.WriteLine,
                (eventId, level) => eventId.Id == RelationalEventId.CommandExecuted.Id,
                DbContextLoggerOptions.None)
            .EnableSensitiveDataLogging();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuoteBig>(e =>
        {
            e.ToTable("QuotesBig");
            e.HasKey(x => x.QuoteId);
        });
    }
}

public static class Helpers
{
    public static bool IsAuthor500(QuoteBig q) => q.AuthorId == 500;
}