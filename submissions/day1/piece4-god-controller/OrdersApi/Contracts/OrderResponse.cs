namespace OrdersApi.Contracts;

public sealed record OrderResponse(
    int Id,
    string Status,
    string CustomerEmail,
    decimal Subtotal,
    decimal Discount,
    decimal Shipping,
    decimal Tax,
    decimal Total,
    IReadOnlyList<OrderItemResponse> Items);

public sealed record OrderItemResponse(int ProductId, int Quantity, decimal UnitPrice, decimal LineTotal);
