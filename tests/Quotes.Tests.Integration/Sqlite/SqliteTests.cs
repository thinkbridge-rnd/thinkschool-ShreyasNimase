using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration.Sqlite;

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

[Trait("Db", "Sqlite")]
public sealed class SqliteQuoteListCacheTests : QuoteListCacheTests
{
    protected override QuotesApiFactory CreateFactory() => new SqliteQuotesApiFactory();
}
