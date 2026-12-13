using Testcontainers.MsSql;

namespace Quotes.Tests.Integration.Infrastructure;

// One real SQL Server 2022 container for the whole test run, started before the first test of the
// "SqlServer" collection and removed after the last. Starting it takes ~10-20 s, too slow per test;
// isolation comes from one database per test instead (see SqlServerQuotesApiFactory).
//
// Testcontainers picks a random free host port and generates the sa password at runtime, so the
// connection string only exists once the container is up. Nothing secret is stored in the repo.
// Needs Docker. The first run pulls the image (~1.5 GB); later runs on the same machine reuse it.
public sealed class SqlServerContainerFixture : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    private readonly MsSqlContainer _container = new MsSqlBuilder(Image).Build();

    // Points at the server's master database; each factory swaps in its own database name.
    public string ConnectionString => _container.GetConnectionString();

    // Returns once SQL Server accepts connections (the module's built-in wait strategy).
    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

// xUnit v2 has no assembly-wide fixture; a collection fixture is the usual way to share one
// expensive resource. Every class marked [Collection(SqlServerCollection.Name)] gets the same
// SqlServerContainerFixture instance. Tests in one collection run one after another.
[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerContainerFixture>
{
    public const string Name = "SqlServer";
}
