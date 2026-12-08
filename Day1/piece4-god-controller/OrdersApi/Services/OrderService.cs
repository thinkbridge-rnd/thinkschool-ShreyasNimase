using OrdersApi.Contracts;
using OrdersApi.Models;
using OrdersApi.Repositories;
using OrdersApi.Services.Coupons;

namespace OrdersApi.Services;

public sealed class OrderService(
    IOrderRepository repository,
    IEnumerable<ICoupon> coupons,
    IAuditLog auditLog,
    TimeProvider timeProvider,
    ILogger<OrderService> logger) : IOrderService
{
    private const string StatusPending = "Pending";
    private const string StatusConfirmed = "Confirmed";
    private static readonly TimeSpan ConfirmationDelay = TimeSpan.FromMilliseconds(50);

    public async Task<CreateOrderResult> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        if (!TryNormalizeEmail(request.CustomerEmail, out var email, out var emailError))
        {
            return CreateOrderResult.Invalid(emailError);
        }

        var name = NormalizeName(request.CustomerName);

        if (!TryMergeLines(request.Items, out var lines, out var linesError))
        {
            return CreateOrderResult.Invalid(linesError);
        }

        var shippingMethod = (request.ShippingMethod ?? ShippingMethods.Standard).Trim().ToLowerInvariant();
        if (!ShippingMethods.IsKnown(shippingMethod))
        {
            return CreateOrderResult.Invalid($"Unknown shipping method: {shippingMethod}");
        }

        string? shippingAddress = null;
        if (shippingMethod != ShippingMethods.Pickup)
        {
            if (!TryFormatAddress(request.Address, out shippingAddress, out var addressError))
            {
                return CreateOrderResult.Invalid(addressError);
            }
        }

        var products = await repository.GetProductsAsync(lines.Select(l => l.ProductId).ToList(), cancellationToken);
        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                return CreateOrderResult.ProductNotFound(line.ProductId);
            }
            if (!product.IsActive)
            {
                return CreateOrderResult.Invalid($"Product is no longer available: {product.Name}");
            }
        }

        foreach (var line in lines)
        {
            var product = products[line.ProductId];
            if (product.Stock < line.Quantity)
            {
                return CreateOrderResult.InsufficientStock(product.Name, product.Stock);
            }
        }

        var orderItems = lines.Select(line =>
        {
            var unitPrice = OrderPricing.UnitPrice(products[line.ProductId].Price, line.Quantity);
            return new OrderItem
            {
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                LineTotal = unitPrice * line.Quantity
            };
        }).ToList();
        var subtotal = orderItems.Sum(i => i.LineTotal);

        var coupon = request.CouponCode?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(coupon))
        {
            coupon = null;
        }
        var (discount, freeShipping, couponError) = await ApplyCouponAsync(coupon, subtotal, email, cancellationToken);
        if (couponError is not null)
        {
            return CreateOrderResult.Invalid(couponError);
        }
        discount = Math.Min(discount, subtotal);

        var shipping = OrderPricing.Shipping(shippingMethod, subtotal - discount, freeShipping);
        var country = request.Address?.Country?.Trim().ToUpperInvariant();
        var tax = Math.Round((subtotal - discount + shipping) * OrderPricing.TaxRate(country), 2);
        var total = subtotal - discount + shipping + tax;

        var order = new Order
        {
            CustomerEmail = email,
            CustomerName = name,
            ShippingAddress = shippingAddress,
            CouponCode = coupon,
            Subtotal = subtotal,
            Discount = discount,
            Shipping = shipping,
            Tax = tax,
            Total = total,
            Status = StatusPending,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
            Items = orderItems
        };
        repository.Add(order);

        foreach (var line in lines)
        {
            products[line.ProductId].Stock -= line.Quantity;
        }

        await repository.SaveChangesAsync(cancellationToken);

        // The order and the stock change are committed. From here on we finish the job even if
        // the client disconnects, so the order is not left Pending without an audit record.
        await auditLog.RecordOrderCreatedAsync(order.Id, CancellationToken.None);

        logger.LogInformation("Sending confirmation for order {OrderId}", order.Id);
        await Task.Delay(ConfirmationDelay, timeProvider, CancellationToken.None);
        order.Status = StatusConfirmed;
        await repository.SaveChangesAsync(CancellationToken.None);

        return CreateOrderResult.Created(ToResponse(order));
    }

    private static bool TryNormalizeEmail(string? rawEmail, out string email, out string error)
    {
        email = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            error = "Customer email is required";
            return false;
        }

        var candidate = rawEmail.Trim().ToLowerInvariant();
        if (candidate.Length > OrderLimits.MaxEmailLength)
        {
            error = "Customer email is too long";
            return false;
        }

        var at = candidate.IndexOf('@');
        var domain = at >= 0 ? candidate[(at + 1)..] : string.Empty;
        var valid = at > 0
            && at < candidate.Length - 1
            && candidate.Count(c => c == '@') == 1
            && !candidate.Contains(' ')
            && domain.Contains('.')
            && !domain.StartsWith('.')
            && !domain.EndsWith('.');
        if (!valid)
        {
            error = "Customer email is invalid";
            return false;
        }

        email = candidate;
        return true;
    }

    private static string? NormalizeName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return null;
        }
        var name = rawName.Trim();
        return name.Length > OrderLimits.MaxNameLength ? name[..OrderLimits.MaxNameLength] : name;
    }

    private static bool TryMergeLines(List<OrderLineDto>? items, out List<OrderLineDto> merged, out string error)
    {
        merged = [];
        error = string.Empty;

        if (items is null || items.Count == 0)
        {
            error = "Order must contain at least one item";
            return false;
        }
        if (items.Count > OrderLimits.MaxLines)
        {
            error = $"Order cannot contain more than {OrderLimits.MaxLines} items";
            return false;
        }

        foreach (var line in items)
        {
            if (line is null)
            {
                error = "Order item cannot be null";
                return false;
            }
            if (line.ProductId <= 0)
            {
                error = $"Invalid product id: {line.ProductId}";
                return false;
            }
            if (line.Quantity <= 0)
            {
                error = $"Quantity must be greater than zero for product {line.ProductId}";
                return false;
            }

            var existing = merged.FirstOrDefault(m => m.ProductId == line.ProductId);
            if (existing is not null)
            {
                existing.Quantity += line.Quantity;
            }
            else
            {
                merged.Add(new OrderLineDto { ProductId = line.ProductId, Quantity = line.Quantity });
            }
        }

        // Checked after merging, so two lines of 60 cannot add up to 120.
        var overLimit = merged.FirstOrDefault(m => m.Quantity > OrderLimits.MaxQuantityPerProduct);
        if (overLimit is not null)
        {
            error = $"Quantity cannot exceed {OrderLimits.MaxQuantityPerProduct} for product {overLimit.ProductId}";
            return false;
        }

        return true;
    }

    private static bool TryFormatAddress(AddressDto? address, out string? formatted, out string error)
    {
        formatted = null;
        error = string.Empty;

        if (address is null)
        {
            error = "Address is required for delivery";
            return false;
        }
        if (string.IsNullOrWhiteSpace(address.Line1))
        {
            error = "Address line 1 is required";
            return false;
        }
        if (string.IsNullOrWhiteSpace(address.City))
        {
            error = "City is required";
            return false;
        }
        if (string.IsNullOrWhiteSpace(address.PostalCode))
        {
            error = "Postal code is required";
            return false;
        }
        if (string.IsNullOrWhiteSpace(address.Country) || address.Country.Trim().Length != 2)
        {
            error = "Country must be a 2-letter code";
            return false;
        }

        var line2 = string.IsNullOrWhiteSpace(address.Line2) ? string.Empty : $", {address.Line2.Trim()}";
        formatted = $"{address.Line1.Trim()}{line2}, {address.City.Trim()} {address.PostalCode.Trim()}, {address.Country.Trim().ToUpperInvariant()}";
        return true;
    }

    private async Task<(decimal Discount, bool FreeShipping, string? Error)> ApplyCouponAsync(
        string? coupon, decimal subtotal, string email, CancellationToken cancellationToken)
    {
        if (coupon is null)
        {
            return (0m, false, null);
        }

        var rule = coupons.FirstOrDefault(c => c.Matches(coupon));
        if (rule is null)
        {
            return (0m, false, "Invalid coupon code");
        }

        var result = await rule.ApplyAsync(coupon, subtotal, email, cancellationToken);
        return (result.Discount, result.FreeShipping, result.Error);
    }

    private static OrderResponse ToResponse(Order order) => new(
        order.Id,
        order.Status,
        order.CustomerEmail,
        order.Subtotal,
        order.Discount,
        order.Shipping,
        order.Tax,
        order.Total,
        order.Items.Select(i => new OrderItemResponse(i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal)).ToList());
}
