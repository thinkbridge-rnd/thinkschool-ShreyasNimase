using OrdersApi.Repositories;

namespace OrdersApi.Services.Coupons;

public sealed class Welcome5Coupon(IOrderRepository repository) : ICoupon
{
    public bool Matches(string code) => code == CouponCodes.Welcome5;

    public async Task<CouponResult> ApplyAsync(string code, decimal subtotal, string customerEmail, CancellationToken cancellationToken) =>
        await repository.CustomerHasOrdersAsync(customerEmail, cancellationToken)
            ? CouponResult.Rejected($"{CouponCodes.Welcome5} is only valid on a first order")
            : new CouponResult(OrderPricing.Welcome5Amount, false, null);
}
