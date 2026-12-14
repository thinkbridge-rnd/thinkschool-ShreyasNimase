namespace OrdersApi.Services.Coupons;

public sealed class Save10Coupon : ICoupon
{
    public bool Matches(string code) => code == CouponCodes.Save10;

    public Task<CouponResult> ApplyAsync(string code, decimal subtotal, string customerEmail, CancellationToken cancellationToken) =>
        Task.FromResult(subtotal < OrderPricing.Save10MinimumSubtotal
            ? CouponResult.Rejected($"{CouponCodes.Save10} requires a subtotal of at least {OrderPricing.Save10MinimumSubtotal}")
            : new CouponResult(Math.Round(subtotal * OrderPricing.Save10Rate, 2), false, null));
}
