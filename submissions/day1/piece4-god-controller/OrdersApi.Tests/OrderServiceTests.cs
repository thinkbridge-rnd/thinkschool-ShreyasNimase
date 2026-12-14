using Microsoft.Extensions.Logging.Abstractions;
using OrdersApi.Models;
using OrdersApi.Repositories;
using OrdersApi.Services;
using OrdersApi.Services.Coupons;

namespace OrdersApi.Tests;

public class OrderServiceTests
{



    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeOrderRepository _repository = new(
        new Product { Id = 1, Name = "Wireless Mouse", Sku = "MS-002", Price = 24.50m, Stock = 500 }, 
        new Product
    {
        Id = 2, Name = "USB Hub",
        Sku = "HB-004", Price = 39.95m, Stock = 5
    });
     


    private OrderService CreateService()
    {
        var timeProvider = new FixedTimeProvider(Now);
        ICoupon[] coupons =
        [
            new Save10Coupon(),
            new Welcome5Coupon(_repository),
            new FreeShipCoupon(),
            new PromoCoupon(timeProvider)
        ];
        return new OrderService(
            _repository,
            coupons,
            new FakeAuditLog(),
            timeProvider,
            NullLogger<OrderService>.Instance);
    }

 // Test: validation rejects orders with negative quantity
    [Fact]
    public async Task Negative_quantity_is_rejected()
    {
        var request = new CreateOrderRequest
        {
            CustomerEmail = "buyer@example.com",
            ShippingMethod = "pickup",
            Items = [new OrderLineDto { ProductId = 1, Quantity = -1 }]
        };

        var result = await CreateService().CreateOrderAsync(request, CancellationToken.None);

        Assert.Equal(OrderFailure.Invalid, result.Failure);
        Assert.Equal("Quantity must be greater than zero for product 1", result.Error!.Error);
        Assert.Empty(_repository.AddedOrders);
    }

    // Test: validation rejects orders with zero quantity
    [Fact]
    public async Task Zero_quantity_is_rejected()
    {
        var request = new CreateOrderRequest
        {
            CustomerEmail = "buyer@example.com",
            ShippingMethod = "pickup",
            Items = [new OrderLineDto { ProductId = 1, Quantity = 0 }]
        };

        var result = await CreateService().CreateOrderAsync(request, CancellationToken.None);

        Assert.Equal(OrderFailure.Invalid, result.Failure);
        Assert.Equal("Quantity must be greater than zero for product 1", result.Error!.Error);
        Assert.Empty(_repository.AddedOrders);
    }

    // Test: validation rejects orders when quantity exceeds available stock
[Fact]
public async Task Quantity_exceeds_stock_is_rejected()
{
    var request = new CreateOrderRequest
    {
        CustomerEmail = "buyer@example.com",
        ShippingMethod = "pickup",
        Items = [new OrderLineDto { ProductId = 2, Quantity = 6 }]
    };

    var result = await CreateService().CreateOrderAsync(
        request, CancellationToken.None);

    Assert.Equal(OrderFailure.InsufficientStock, result.Failure);
    Assert.Equal("Insufficient stock for USB Hub", result.Error!.Error);
    Assert.Empty(_repository.AddedOrders);
}

    [Fact]
    public async Task Pickup_without_address_succeeds_with_zero_tax()
    {
        var request = new CreateOrderRequest
        {
            CustomerEmail = "buyer@example.com",
            ShippingMethod = "pickup",
            Address = null,
            Items = [new OrderLineDto { ProductId = 1, Quantity = 2 }]
        };

        var result = await CreateService().CreateOrderAsync(request, CancellationToken.None);

        Assert.True(result.Succeeded, result.Error?.Error);
        Assert.Equal(49.00m, result.Order!.Subtotal);
        Assert.Equal(0m, result.Order.Shipping);
        Assert.Equal(0m, result.Order.Tax);
        Assert.Equal("Confirmed", result.Order.Status);
    }

    [Fact]
    public async Task Merged_quantity_over_100_is_rejected()
    {
        var request = new CreateOrderRequest
        {
            CustomerEmail = "buyer@example.com",
            ShippingMethod = "pickup",
            Items =
            [
                new OrderLineDto { ProductId = 1, Quantity = 60 },
                new OrderLineDto { ProductId = 1, Quantity = 60 }
            ]
        };

        var result = await CreateService().CreateOrderAsync(request, CancellationToken.None);

        Assert.Equal(OrderFailure.Invalid, result.Failure);
        Assert.Equal("Quantity cannot exceed 100 for product 1", result.Error!.Error);
        Assert.Empty(_repository.AddedOrders);
    }

    [Fact]
    public async Task Expired_promo_code_is_rejected()
    {
        var request = new CreateOrderRequest
        {
            CustomerEmail = "buyer@example.com",
            ShippingMethod = "pickup",
            CouponCode = "PROMO-20261207", // the day before Now
            Items = [new OrderLineDto { ProductId = 1, Quantity = 1 }]
        };

        var result = await CreateService().CreateOrderAsync(request, CancellationToken.None);

        Assert.Equal(OrderFailure.Invalid, result.Failure);
        Assert.Equal("Promo code has expired", result.Error!.Error);
        Assert.Empty(_repository.AddedOrders);
    }

    private sealed class FakeOrderRepository(params Product[] products) : IOrderRepository
    {
        private readonly Dictionary<int, Product> _products = products.ToDictionary(p => p.Id);
        private int _nextOrderId = 1;

        public List<Order> AddedOrders { get; } = [];

        public Task<IReadOnlyDictionary<int, Product>> GetProductsAsync(
            IReadOnlyCollection<int> productIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<int, Product>>(
                _products.Where(p => productIds.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value));

        public Task<bool> CustomerHasOrdersAsync(string customerEmail, CancellationToken cancellationToken) =>
            Task.FromResult(AddedOrders.Any(o => o.CustomerEmail == customerEmail));

        public void Add(Order order) => AddedOrders.Add(order);

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            foreach (var order in AddedOrders.Where(o => o.Id == 0))
            {
                order.Id = _nextOrderId++;
            }
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAuditLog : IAuditLog
    {
        public Task RecordOrderCreatedAsync(int orderId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
