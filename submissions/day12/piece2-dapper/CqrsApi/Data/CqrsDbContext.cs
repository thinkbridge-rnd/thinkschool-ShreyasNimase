using Microsoft.EntityFrameworkCore;

public class Author
{
    public int AuthorId { get; set; }
    public string Name { get; set; } = "";
    public List<Quote> Quotes { get; set; } = new();
}

public class Quote
{
    public int QuoteId { get; set; }
    public int AuthorId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class CqrsDbContext : DbContext
{
    public CqrsDbContext(DbContextOptions<CqrsDbContext> options) : base(options) { }

    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Quote> Quotes => Set<Quote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Author>(e =>
        {
            e.ToTable("CqrsAuthors");
            e.HasKey(x => x.AuthorId);
            e.HasMany(x => x.Quotes).WithOne().HasForeignKey(q => q.AuthorId);
        });
        modelBuilder.Entity<Quote>(e =>
        {
            e.ToTable("CqrsQuotes");
            e.HasKey(x => x.QuoteId);
        });
    }
}