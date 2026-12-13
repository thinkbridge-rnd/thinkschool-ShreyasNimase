namespace OrdersApi.Models;

public class CreateOrderRequest
{
    public string? CustomerEmail { get; set; }
    public string? CustomerName { get; set; }
    public AddressDto? Address { get; set; }
    public string? CouponCode { get; set; }
    public string? ShippingMethod { get; set; }
    public List<OrderLineDto>? Items { get; set; }
}

public class OrderLineDto
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class AddressDto
{
    public string? Line1 { get; set; }
    public string? Line2 { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}
