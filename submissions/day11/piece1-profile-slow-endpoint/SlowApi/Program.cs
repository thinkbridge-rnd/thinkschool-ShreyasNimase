using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("PerfDb")
    ?? "Server=localhost;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True;";
var logSql = builder.Configuration.GetValue<bool>("LogSql");

builder.Services.AddDbContext<PerfDbContext>(options =>
{
    options.UseSqlServer(connectionString);
    if (logSql)
    {
        // prints only the executed SQL, used to capture evidence
        options.LogTo(
            Console.WriteLine,
            (eventId, level) => eventId.Id == RelationalEventId.CommandExecuted.Id,
            DbContextLoggerOptions.None);
    }
});

var app = builder.Build();

// DELIBERATELY SLOW: N+1 queries, and PerfQuotes has no index on AuthorId
app.MapGet("/api/perf/authors-slow", async (int? take, PerfDbContext db, CancellationToken ct) =>
{
    var count = Math.Clamp(take ?? 100, 1, 1000);

    // query 1: load the authors
    var authors = await db.Authors
        .OrderBy(a => a.AuthorId)
        .Take(count)
        .ToListAsync(ct);

    var result = new List<AuthorSummary>();
    foreach (var author in authors)
    {
        // queries 2..N+1: one query per author (the N+1)
        var quotes = await db.Quotes
            .Where(q => q.AuthorId == author.AuthorId)
            .ToListAsync(ct);

        var latest = quotes.OrderByDescending(q => q.CreatedAt).FirstOrDefault();
        result.Add(new AuthorSummary(author.AuthorId, author.Name, quotes.Count, latest?.Text));
    }

    return Results.Ok(result);
});

app.Run();

public record AuthorSummary(int AuthorId, string Name, int QuoteCount, string? LatestQuote);

public class PerfAuthor
{
    public int AuthorId { get; set; }
    public string Name { get; set; } = "";
}

public class PerfQuote
{
    public int QuoteId { get; set; }
    public int AuthorId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class PerfDbContext : DbContext
{
    public PerfDbContext(DbContextOptions<PerfDbContext> options) : base(options) { }

    public DbSet<PerfAuthor> Authors => Set<PerfAuthor>();
    public DbSet<PerfQuote> Quotes => Set<PerfQuote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PerfAuthor>(e =>
        {
            e.ToTable("PerfAuthors");
            e.HasKey(x => x.AuthorId);
            e.Property(x => x.AuthorId).ValueGeneratedNever();
        });
        modelBuilder.Entity<PerfQuote>(e =>
        {
            e.ToTable("PerfQuotes");
            e.HasKey(x => x.QuoteId);
            e.Property(x => x.QuoteId).ValueGeneratedNever();
        });
    }
}