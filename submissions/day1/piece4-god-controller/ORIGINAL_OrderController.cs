using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using OrdersApi.Data;
using OrdersApi.Models;

namespace OrdersApi.Controllers;

[Route("api/orders")]
public class OrderController : Controller
{
    private readonly AppDbContext _db;
    private readonly ILogger<OrderController> _logger;

    public OrderController(AppDbContext db, ILogger<OrderController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpPost]
    public async Task<object> Post([FromBody] CreateOrderRequest request)
    {
        if (request == null)
        {
            return BadRequest(new { error = "Request body is required" });
        }

        var email = request.CustomerEmail;
        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest(new { error = "Customer email is required" });
        }
        email = email.Trim().ToLower();
        if (email.Length > 320)
        {
            return BadRequest(new { error = "Customer email is too long" });
        }
        if (!email.Contains("@") || email.StartsWith("@") || email.EndsWith("@"))
        {
            return BadRequest(new { error = "Customer email is invalid" });
        }
        var domain = email.Substring(email.IndexOf("@") + 1);
        if (!domain.Contains(".") || domain.StartsWith(".") || domain.EndsWith("."))
        {
            return BadRequest(new { error = "Customer email is invalid" });
        }
        if (email.Contains(" ") || email.Count(c => c == '@') > 1)
        {
            return BadRequest(new { error = "Customer email is invalid" });
        }

        string? name = null;
        if (!string.IsNullOrWhiteSpace(request.CustomerName))
        {
            name = request.CustomerName.Trim();
            if (name.Length > 100)
            {
                name = name.Substring(0, 100);
            }
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            return BadRequest(new { error = "Order must contain at least one item" });
        }
        if (request.Items.Count > 50)
        {
            return BadRequest(new { error = "Order cannot contain more than 50 items" });
        }

        var merged = new List<OrderLineDto>();
        foreach (var line in request.Items)
        {
            if (line == null)
            {
                return BadRequest(new { error = "Order item cannot be null" });
            }
            if (line.ProductId <= 0)
            {
                return BadRequest(new { error = "Invalid product id: " + line.ProductId });
            }
            if (line.Quantity <= 0)
            {
                return BadRequest(new { error = "Quantity must be greater than zero for product " + line.ProductId });
            }
            if (line.Quantity > 100)
            {
                return BadRequest(new { error = "Quantity cannot exceed 100 for product " + line.ProductId });
            }
            var existing = merged.FirstOrDefault(m => m.ProductId == line.ProductId);
            if (existing != null)
            {
                existing.Quantity += line.Quantity;
            }
            else
            {
                merged.Add(new OrderLineDto { ProductId = line.ProductId, Quantity = line.Quantity });
            }
        }

        var shippingMethod = (request.ShippingMethod ?? "standard").Trim().ToLower();
        if (shippingMethod != "standard" && shippingMethod != "express" && shippingMethod != "pickup")
        {
            return BadRequest(new { error = "Unknown shipping method: " + shippingMethod });
        }

        string? shippingAddress = null;
        if (shippingMethod != "pickup")
        {
            if (request.Address == null)
            {
                return BadRequest(new { error = "Address is required for delivery" });
            }
            if (string.IsNullOrWhiteSpace(request.Address.Line1))
            {
                return BadRequest(new { error = "Address line 1 is required" });
            }
            if (string.IsNullOrWhiteSpace(request.Address.City))
            {
                return BadRequest(new { error = "City is required" });
            }
            if (string.IsNullOrWhiteSpace(request.Address.PostalCode))
            {
                return BadRequest(new { error = "Postal code is required" });
            }
            if (string.IsNullOrWhiteSpace(request.Address.Country) || request.Address.Country.Trim().Length != 2)
            {
                return BadRequest(new { error = "Country must be a 2-letter code" });
            }
            shippingAddress = request.Address.Line1.Trim()
                + (string.IsNullOrWhiteSpace(request.Address.Line2) ? "" : ", " + request.Address.Line2.Trim())
                + ", " + request.Address.City.Trim()
                + " " + request.Address.PostalCode.Trim()
                + ", " + request.Address.Country.Trim().ToUpper();
        }

        var products = new Dictionary<int, Product>();
        foreach (var line in merged)
        {
            var product = _db.Products.FirstOrDefault(p => p.Id == line.ProductId);
            if (product == null)
            {
                return NotFound(new { error = "Product not found: " + line.ProductId });
            }
            if (!product.IsActive)
            {
                return BadRequest(new { error = "Product is no longer available: " + product.Name });
            }
            products[line.ProductId] = product;
        }

        for (int i = 0; i < merged.Count - 1; i++)
        {
            var line = merged[i];
            var product = products[line.ProductId];
            if (product.Stock < line.Quantity)
            {
                return Conflict(new { error = "Insufficient stock for " + product.Name, available = product.Stock });
            }
        }

        decimal subtotal = 0;
        var orderItems = new List<OrderItem>();
        foreach (var line in merged)
        {
            var product = products[line.ProductId];
            var unitPrice = product.Price;
            if (line.Quantity >= 10)
            {
                unitPrice = Math.Round(unitPrice * 0.95m, 2);
            }
            var lineTotal = unitPrice * line.Quantity;
            subtotal += lineTotal;
            orderItems.Add(new OrderItem
            {
                ProductId = product.Id,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                LineTotal = lineTotal
            });
        }

        decimal discount = 0;
        bool freeShipping = false;
        string? coupon = null;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            coupon = request.CouponCode.Trim().ToUpper();
            if (coupon == "SAVE10")
            {
                if (subtotal < 50)
                {
                    return BadRequest(new { error = "SAVE10 requires a subtotal of at least 50" });
                }
                discount = Math.Round(subtotal * 0.10m, 2);
            }
            else if (coupon == "WELCOME5")
            {
                var hasOrders = _db.Orders.Any(o => o.CustomerEmail == email);
                if (hasOrders)
                {
                    return BadRequest(new { error = "WELCOME5 is only valid on a first order" });
                }
                discount = 5m;
            }
            else if (coupon == "FREESHIP")
            {
                freeShipping = true;
            }
            else if (coupon.StartsWith("PROMO-"))
            {
                try
                {
                    var expiry = DateTime.ParseExact(coupon.Substring(6), "yyyyMMdd", CultureInfo.InvariantCulture);
                    if (expiry >= DateTime.UtcNow.Date)
                    {
                        discount = Math.Round(subtotal * 0.15m, 2);
                    }
                }
                catch { }
            }
            else
            {
                return BadRequest(new { error = "Invalid coupon code" });
            }
        }
        if (discount > subtotal)
        {
            discount = subtotal;
        }

        decimal shipping = 0;
        if (shippingMethod == "standard")
        {
            shipping = subtotal - discount >= 100 ? 0 : 7.99m;
        }
        else if (shippingMethod == "express")
        {
            shipping = 19.99m;
        }
        if (freeShipping)
        {
            shipping = 0;
        }

        decimal taxRate;
        var country = request.Address.Country.Trim().ToUpper();
        if (country == "US")
        {
            taxRate = 0.07m;
        }
        else if (country == "GB")
        {
            taxRate = 0.20m;
        }
        else if (country == "DE" || country == "FR")
        {
            taxRate = 0.19m;
        }
        else
        {
            taxRate = 0m;
        }
        var tax = Math.Round((subtotal - discount + shipping) * taxRate, 2);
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
            Status = "Pending",
            CreatedAt = DateTime.UtcNow,
            Items = orderItems
        };
        _db.Orders.Add(order);

        foreach (var line in merged)
        {
            products[line.ProductId].Stock -= line.Quantity;
        }

        try
        {
            _db.SaveChanges();
        }
        catch { }

        try
        {
            await Task.Run(() => System.IO.File.AppendAllText("orders-audit.log",
                DateTime.UtcNow.ToString("o") + " order=" + order.Id + " email=" + email + " total=" + total + Environment.NewLine));
        }
        catch { }

        try
        {
            _logger.LogInformation("Sending confirmation for order " + order.Id + " to " + email);
            await Task.Delay(50);
            order.Status = "Confirmed";
            _db.SaveChanges();
        }
        catch { }

        return StatusCode(201, new
        {
            id = order.Id,
            status = order.Status,
            customerEmail = order.CustomerEmail,
            subtotal = order.Subtotal,
            discount = order.Discount,
            shipping = order.Shipping,
            tax = order.Tax,
            total = order.Total,
            items = order.Items.Select(i => new { i.ProductId, i.Quantity, i.UnitPrice, i.LineTotal })
        });
    }
}
