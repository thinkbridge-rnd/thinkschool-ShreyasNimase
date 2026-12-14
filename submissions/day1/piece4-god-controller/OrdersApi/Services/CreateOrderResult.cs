using OrdersApi.Contracts;

namespace OrdersApi.Services;

public enum OrderFailure
{
    Invalid,
    ProductNotFound,
    InsufficientStock
}

public sealed class CreateOrderResult
{
    private CreateOrderResult(OrderResponse? order, OrderFailure? failure, ErrorResponse? error)
    {
        Order = order;
        Failure = failure;
        Error = error;
    }

    public OrderResponse? Order { get; }
    public OrderFailure? Failure { get; }
    public ErrorResponse? Error { get; }
    public bool Succeeded => Order is not null;

    public static CreateOrderResult Created(OrderResponse order) => new(order, null, null);

    public static CreateOrderResult Invalid(string message) =>
        new(null, OrderFailure.Invalid, new ErrorResponse(message));

    public static CreateOrderResult ProductNotFound(int productId) =>
        new(null, OrderFailure.ProductNotFound, new ErrorResponse($"Product not found: {productId}"));

    public static CreateOrderResult InsufficientStock(string productName, int available) =>
        new(null, OrderFailure.InsufficientStock, new ErrorResponse($"Insufficient stock for {productName}", available));
}
