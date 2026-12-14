# AI reflection: piece 5

## What I asked for
I used Claude Code to turn the coupon `switch` in `OrderService` into a strategy pattern, so a new coupon does not mean editing the service.

## What Claude got right
Each rule now has its own class behind a small `ICoupon` interface: `Save10Coupon`, `Welcome5Coupon`, `FreeShipCoupon` and `PromoCoupon`. The service only picks the matching rule and applies it. `PROMO-` still matches by prefix, unknown codes still return "Invalid coupon code", and `WELCOME5` still receives the cancellation token. It did not add a factory or base class. I did not reject or correct anything.

## Where a bug could slip through
The unit tests create the coupon classes by hand. If a registration were missing from `Program.cs`, the tests would still pass, but a customer's valid coupon would be rejected. The only coupon behaviour tested is an expired promo. I would add a test that sends a valid coupon through the real API.

## What Copilot saved me, and got wrong
It saved me the repetitive test setup, service calls and assertions. But it guessed error messages that do not exist in my code. Its stock test used quantity 501, which hits the 100-item limit first, so it never tested stock. I changed it to order 6 units of a product with only 5 in stock.

## At 2 AM debugging production
Claude Code, because it can follow a problem across the service, coupon classes and configuration. Copilot helps with small, local code. I would verify either one before applying a fix.
