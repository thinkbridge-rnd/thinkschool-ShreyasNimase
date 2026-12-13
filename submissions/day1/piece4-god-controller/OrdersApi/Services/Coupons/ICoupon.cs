namespace OrdersApi.Services.Coupons;

/// <summary>One coupon rule. Register an implementation with DI to add a coupon.</summary>
public interface ICoupon
{
    /// <summary>True if this rule handles the code (already trimmed and upper-cased).</summary>
    bool Matches(string code);

    Task<CouponResult> ApplyAsync(string code, decimal subtotal, string customerEmail, CancellationToken cancellationToken);
}

public sealed record CouponResult(decimal Discount, bool FreeShipping, string? Error)
{
    public static readonly CouponResult None = new(0m, false, null);

    public static CouponResult Rejected(string error) => new(0m, false, error);
}
