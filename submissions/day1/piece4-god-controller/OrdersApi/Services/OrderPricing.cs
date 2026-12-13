namespace OrdersApi.Services;

public static class ShippingMethods
{
    public const string Standard = "standard";
    public const string Express = "express";
    public const string Pickup = "pickup";

    public static bool IsKnown(string method) => method is Standard or Express or Pickup;
}

public static class CouponCodes
{
    public const string Save10 = "SAVE10";
    public const string Welcome5 = "WELCOME5";
    public const string FreeShip = "FREESHIP";
    public const string PromoPrefix = "PROMO-";
    public const string PromoDateFormat = "yyyyMMdd";
}

public static class OrderLimits
{
    public const int MaxLines = 50;
    public const int MaxQuantityPerProduct = 100;
    public const int MaxEmailLength = 320;
    public const int MaxNameLength = 100;
}

public static class OrderPricing
{
    public const int BulkQuantityThreshold = 10;
    public const decimal BulkUnitPriceFactor = 0.95m;

    public const decimal Save10Rate = 0.10m;
    public const decimal Save10MinimumSubtotal = 50m;
    public const decimal Welcome5Amount = 5m;
    public const decimal PromoRate = 0.15m;

    public const decimal StandardShipping = 7.99m;
    public const decimal StandardFreeShippingThreshold = 100m;
    public const decimal ExpressShipping = 19.99m;

    private static readonly IReadOnlyDictionary<string, decimal> TaxRates = new Dictionary<string, decimal>
    {
        ["US"] = 0.07m,
        ["GB"] = 0.20m,
        ["DE"] = 0.19m,
        ["FR"] = 0.19m
    };

    public static decimal UnitPrice(decimal listPrice, int quantity) =>
        quantity >= BulkQuantityThreshold ? Math.Round(listPrice * BulkUnitPriceFactor, 2) : listPrice;

    public static decimal Shipping(string shippingMethod, decimal discountedSubtotal, bool freeShipping)
    {
        if (freeShipping)
        {
            return 0m;
        }

        return shippingMethod switch
        {
            ShippingMethods.Standard => discountedSubtotal >= StandardFreeShippingThreshold ? 0m : StandardShipping,
            ShippingMethods.Express => ExpressShipping,
            _ => 0m
        };
    }

    /// <summary>Unknown or missing countries are taxed at 0%.</summary>
    public static decimal TaxRate(string? countryCode) =>
        countryCode is not null && TaxRates.TryGetValue(countryCode, out var rate) ? rate : 0m;
}
