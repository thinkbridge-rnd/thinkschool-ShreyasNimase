using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration.SqlServer;

// The same suite on a real SQL Server 2022 container. [Collection] makes xUnit hand every class
// the one shared SqlServerContainerFixture; each test still gets its own database.
// Needs Docker. Run only these with: dotnet test --filter "Db=SqlServer"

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
