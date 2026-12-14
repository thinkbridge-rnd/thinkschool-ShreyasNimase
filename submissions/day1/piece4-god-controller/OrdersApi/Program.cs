using Microsoft.EntityFrameworkCore;
using OrdersApi.Data;
using OrdersApi.Models;
using OrdersApi.Repositories;
using OrdersApi.Services;
using OrdersApi.Services.Coupons;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Orders") ?? "Data Source=orders.db";

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<IOrderRepository, EfOrderRepository>();
builder.Services.AddScoped<ICoupon, Save10Coupon>();
builder.Services.AddScoped<ICoupon, Welcome5Coupon>();
builder.Services.AddScoped<ICoupon, FreeShipCoupon>();
builder.Services.AddScoped<ICoupon, PromoCoupon>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddSingleton<IAuditLog, FileAuditLog>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddControllers();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new Product { Name = "Mechanical Keyboard", Sku = "KB-001", Price = 89.99m, Stock = 25 },
            new Product { Name = "Wireless Mouse", Sku = "MS-002", Price = 24.50m, Stock = 100 },
            new Product { Name = "27\" Monitor", Sku = "MN-003", Price = 279.00m, Stock = 8 },
            new Product { Name = "USB-C Hub", Sku = "HB-004", Price = 39.95m, Stock = 0 },
            new Product { Name = "Laptop Stand", Sku = "LS-005", Price = 45.00m, Stock = 40, IsActive = false });
        db.SaveChanges();
    }
}

app.MapControllers();

app.Run();

public partial class Program;
