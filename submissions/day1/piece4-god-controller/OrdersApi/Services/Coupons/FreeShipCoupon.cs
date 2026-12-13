namespace OrdersApi.Services.Coupons;

public sealed class FreeShipCoupon : ICoupon
{
    public bool Matches(string code) => code == CouponCodes.FreeShip;

    public Task<CouponResult> ApplyAsync(string code, decimal subtotal, string customerEmail, CancellationToken cancellationToken) =>
        Task.FromResult(new CouponResult(0m, true, null));
}
