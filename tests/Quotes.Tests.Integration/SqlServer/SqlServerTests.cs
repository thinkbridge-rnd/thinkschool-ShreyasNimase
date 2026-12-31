using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration.SqlServer;

// Needs Docker.

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerMigrationsTests(SqlServerContainerFixture db) : MigrationsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerQuotesEndpointsTests(SqlServerContainerFixture db) : QuotesEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerAuthEndpointsTests(SqlServerContainerFixture db) : AuthEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerCollectionsEndpointsTests(SqlServerContainerFixture db) : CollectionsEndpointsTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerIsolationTests(SqlServerContainerFixture db) : IsolationTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerTracingTests(SqlServerContainerFixture db) : TracingTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerHealthEndpointTests(SqlServerContainerFixture db) : HealthEndpointTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}

[Collection(SqlServerCollection.Name), Trait("Db", "SqlServer")]
public sealed class SqlServerQuoteListCacheTests(SqlServerContainerFixture db) : QuoteListCacheTests
{
    protected override QuotesApiFactory CreateFactory() => new SqlServerQuotesApiFactory(db.ConnectionString);
}
