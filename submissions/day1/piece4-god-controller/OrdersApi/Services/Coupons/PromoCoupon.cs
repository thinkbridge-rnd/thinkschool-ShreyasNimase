using System.Globalization;

namespace OrdersApi.Services.Coupons;

public sealed class PromoCoupon(TimeProvider timeProvider) : ICoupon
{
    public bool Matches(string code) => code.StartsWith(CouponCodes.PromoPrefix, StringComparison.Ordinal);

    public Task<CouponResult> ApplyAsync(string code, decimal subtotal, string customerEmail, CancellationToken cancellationToken)
    {
        if (!DateTime.TryParseExact(code[CouponCodes.PromoPrefix.Length..], CouponCodes.PromoDateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry))
        {
            return Task.FromResult(CouponResult.Rejected("Promo code is invalid"));
        }
        if (expiry < timeProvider.GetUtcNow().UtcDateTime.Date)
        {
            return Task.FromResult(CouponResult.Rejected("Promo code has expired"));
        }
        return Task.FromResult(new CouponResult(Math.Round(subtotal * OrderPricing.PromoRate, 2), false, null));
    }
}
