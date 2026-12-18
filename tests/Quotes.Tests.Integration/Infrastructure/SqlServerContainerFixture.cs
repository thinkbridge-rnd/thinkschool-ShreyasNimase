using Testcontainers.MsSql;

namespace Quotes.Tests.Integration.Infrastructure;

// Shared by the run: starting the container is too slow per test; isolation is one database per test.
public sealed class SqlServerContainerFixture : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    private readonly MsSqlContainer _container = new MsSqlBuilder(Image).Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

// xUnit v2 has no assembly-wide fixture, so a collection fixture shares the container.
[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerContainerFixture>
{
    public const string Name = "SqlServer";
}
