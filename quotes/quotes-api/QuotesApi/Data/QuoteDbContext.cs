using Microsoft.EntityFrameworkCore;
using QuotesApi.Models;

namespace QuotesApi.Data;

public class QuoteDbContext : DbContext
{
    public QuoteDbContext(DbContextOptions<QuoteDbContext> options) : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Collection> Collections => Set<Collection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quote>(entity =>
        {
            entity.Property(q => q.Author).HasMaxLength(100).IsRequired();
            entity.Property(q => q.Text).HasMaxLength(1000).IsRequired();
        });

        modelBuilder.Entity<Collection>(entity =>
{
    entity.Property(c => c.Name).HasMaxLength(80).IsRequired();
    entity.Property(c => c.OwnerId).IsRequired();
    entity.OwnsMany(c => c.Items, items =>
    {
        items.WithOwner().HasForeignKey("CollectionId");
        items.HasKey("CollectionId", nameof(CollectionItem.QuoteId));
    });
});
    }
}