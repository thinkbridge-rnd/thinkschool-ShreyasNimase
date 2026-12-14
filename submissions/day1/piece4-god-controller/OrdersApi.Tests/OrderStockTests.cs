using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using OrdersApi.Data;

namespace OrdersApi.Tests;

public sealed class OrderStockTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"orders-test-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _factory;

    public OrderStockTests()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.UseSetting("ConnectionStrings:Orders", $"Data Source={_dbPath}"));
    }

    [Fact]
    public async Task Post_returns_409_when_quantity_exceeds_stock_of_only_line()
    {
        var client = _factory.CreateClient(); // starts the app: creates and seeds the temp database

        int productId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = db.Products.Single(p => p.Sku == "MS-002");
            product.Stock = 1;
            db.SaveChanges();
            productId = product.Id;
        }

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            customerEmail = "buyer@example.com",
            customerName = "Test Buyer",
            shippingMethod = "standard",
            address = new
            {
                line1 = "1 Main Street",
                city = "Springfield",
                postalCode = "12345",
                country = "US"
            },
            items = new[] { new { productId, quantity = 2 } }
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }
}
