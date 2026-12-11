using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration.Sqlite;

// The piece 6 suite, unchanged: every inherited [Fact] runs on in-memory SQLite. No Docker needed.
// Run only these with: dotnet test --filter "Db!=SqlServer"

[Trait("Db", "Sqlite")]
public sealed class SqliteMigrationsTests : MigrationsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteQuotesEndpointsTests : QuotesEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteAuthEndpointsTests : AuthEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteCollectionsEndpointsTests : CollectionsEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteIsolationTests : IsolationTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteTracingTests : TracingTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}

[Trait("Db", "Sqlite")]
public sealed class SqliteHealthEndpointTests : HealthEndpointTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}
