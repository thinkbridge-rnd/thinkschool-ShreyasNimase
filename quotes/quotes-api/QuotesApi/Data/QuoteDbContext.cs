using Microsoft.EntityFrameworkCore;
using QuotesApi.Models;

namespace QuotesApi.Data;

public class QuoteDbContext : DbContext
{
    public QuoteDbContext(DbContextOptions<QuoteDbContext> options) : base(options)
    {
    }

    // For provider-specific subclasses (SqlServerQuoteDbContext): they pass their own
    // DbContextOptions<TSubclass>, which is not a DbContextOptions<QuoteDbContext>.
    protected QuoteDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quote>(entity =>
        {
            entity.Property(q => q.Author).HasMaxLength(Quote.MaxAuthorLength).IsRequired();
            entity.Property(q => q.Text).HasMaxLength(Quote.MaxTextLength).IsRequired();
            entity.Property(q => q.OwnerId).IsRequired();
            entity.HasQueryFilter(q => !q.IsDeleted);   // deleted quotes are hidden from every query
        });

        modelBuilder.Entity<Collection>(entity =>
{
    entity.Property(c => c.Name).HasMaxLength(80).IsRequired();
    entity.Property(c => c.OwnerId).IsRequired();
    entity.OwnsMany(c => c.Items, items =>
    {
        items.WithOwner().HasForeignKey("CollectionId");
        items.HasKey("CollectionId", nameof(CollectionItem.QuoteId));
        // QuoteId points at an existing quote; the app sets it. Without this, EF's convention makes
        // the non-FK int key part database-generated -> IDENTITY on SQL Server, and every insert fails
        // ("Cannot insert explicit value for identity column"). SQLite never showed it.
        items.Property(i => i.QuoteId).ValueGeneratedNever();
    });
});

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(u => u.Email).HasMaxLength(User.MaxEmailLength).IsRequired();
            entity.HasIndex(u => u.Email).IsUnique();          // one account per email, enforced by the database
            entity.Property(u => u.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();   // SHA-256 = 64 hex chars
            entity.HasIndex(t => t.TokenHash).IsUnique();     // lookup by hash on every refresh
            entity.HasIndex(t => t.FamilyId);                 // revoke the whole chain in one query
            entity.Property(t => t.ReplacedByTokenHash).HasMaxLength(64);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);            // deleting a user deletes their tokens
        });
    }
}