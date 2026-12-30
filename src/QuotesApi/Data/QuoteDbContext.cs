using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using QuotesApi.Models;

namespace QuotesApi.Data;

public class QuoteDbContext : DbContext
{
    // The database drops DateTimeKind, so restore UTC on read.
    private static readonly ValueConverter<DateTime, DateTime> _asUtc =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    public QuoteDbContext(DbContextOptions<QuoteDbContext> options) : base(options)
    {
    }

    protected QuoteDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Quote>(entity =>
        {
            entity.Property(q => q.Author).HasMaxLength(Quote.MaxAuthorLength).IsRequired();
            entity.Property(q => q.Text).HasMaxLength(Quote.MaxTextLength).IsRequired();
            entity.HasOne<User>().WithMany().HasForeignKey(q => q.OwnerId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(q => q.CreatedAtUtc).HasConversion(_asUtc);
            entity.HasQueryFilter(q => !q.IsDeleted);
        });

        modelBuilder.Entity<Collection>(entity =>
{
    entity.Property(c => c.Name).HasMaxLength(80).IsRequired();
    entity.HasOne<User>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Restrict);
    entity.Property(c => c.Version).IsConcurrencyToken();
    entity.OwnsMany(c => c.Items, items =>
    {
        items.WithOwner().HasForeignKey("CollectionId");
        items.HasKey("CollectionId", nameof(CollectionItem.QuoteId));
        // Without this, EF makes the int key part IDENTITY on SQL Server and inserts fail.
        items.Property(i => i.QuoteId).ValueGeneratedNever();
        items.Property(i => i.AddedAt).HasConversion(_asUtc);
        items.HasOne<Quote>()
            .WithMany()
            .HasForeignKey(i => i.QuoteId)
            .OnDelete(DeleteBehavior.Restrict);
    });
});

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Users_HasCredential", "PasswordHash IS NOT NULL OR EntraObjectId IS NOT NULL"));
            entity.Property(u => u.Email).HasMaxLength(User.MaxEmailLength);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.PasswordHash).HasMaxLength(User.MaxPasswordHashLength).IsUnicode(false);
            entity.HasIndex(u => u.EntraObjectId).IsUnique();
            entity.Property(u => u.DisplayName).HasMaxLength(User.MaxDisplayNameLength);
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(m => new { m.Subscription, m.MessageId });
            entity.Property(m => m.Subscription).HasMaxLength(ProcessedMessage.MaxSubscriptionLength);
            entity.Property(m => m.MessageId).HasMaxLength(ProcessedMessage.MaxMessageIdLength);
            entity.Property(m => m.ProcessedAtUtc).HasConversion(_asUtc);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.Property(m => m.MessageId).HasMaxLength(ProcessedMessage.MaxMessageIdLength);
            entity.Property(m => m.Type).HasMaxLength(OutboxMessage.MaxTypeLength);
            entity.Property(m => m.Payload).HasMaxLength(OutboxMessage.MaxPayloadLength);
            entity.Property(m => m.CreatedAtUtc).HasConversion(_asUtc);
            entity.Property(m => m.SentAtUtc).HasConversion(_asUtc);
            entity.Property(m => m.LastError).HasMaxLength(OutboxMessage.MaxLastErrorLength);
            entity.HasIndex(m => m.SentAtUtc);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.FamilyId);
            entity.Property(t => t.RevokedAt).IsConcurrencyToken();
            entity.Property(t => t.ReplacedByTokenHash).HasMaxLength(64);

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
