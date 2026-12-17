using Microsoft.EntityFrameworkCore;

public class QuoteBig
{
    public int QuoteId { get; set; }
    public int AuthorId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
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
        options.UseSqlServer(_connectionString);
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