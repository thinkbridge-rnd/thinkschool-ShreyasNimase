using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

public abstract class MigrationsTests
{
    protected abstract QuotesApiFactory CreateFactory();

    [Fact]
    public async Task Startup_FreshDatabase_AppliesEveryMigration()
    {
        await using var factory = CreateFactory();
        _ = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        var all = db.Database.GetMigrations();

        all.Should().NotBeEmpty();
        applied.Should().Equal(all);
    }

    [Fact]
    public async Task Startup_FreshDatabase_HasNoPendingMigrations()
    {
        await using var factory = CreateFactory();
        _ = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync();

        pending.Should().BeEmpty();
    }
}
