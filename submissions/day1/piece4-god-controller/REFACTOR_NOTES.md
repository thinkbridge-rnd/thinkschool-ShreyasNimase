# Refactor notes: OrderController.cs

## Bugs

| # | Smell (where) | Consequence | Intended fix |
|---|---|---|---|
| 1 | Off-by-one: `i < merged.Count - 1` | Last item’s stock is never checked, so stock can go negative | Check every line |
| 2 | Null dereference: `request.Address.Country` in tax section | Pickup order without an address returns 500 | Handle a missing address (0% tax, as for unlisted countries) |
| 3 | Quantity limit checked before merging lines | Two lines of 100 pass as 200 | Check the limit after merging |
| 4 | Expired or badly formed `PROMO-` code is ignored | Customer gets no discount and no error | Use `TryParseExact` and return 400 |

## Error handling

| # | Smell (where) | Consequence | Intended fix |
|---|---|---|---|
| 5 | Empty catch around PROMO date parsing | Hides why the coupon failed | Remove it |
| 6 | Empty catch around `SaveChanges` | Can return 201 for an order that was not saved | Remove it |
| 7 | Empty catch around audit file write | Audit records are lost silently | Catch `IOException`, log, rethrow |
| 8 | Empty catch around confirmation step | Order can stay `Pending` with no trace | Remove it |

## Design and data access

| # | Smell (where) | Consequence | Intended fix |
|---|---|---|---|
| 9 | One huge `Post` method | Hard to read, test or change | Controller, service and repository layers with DI |
| 10 | Synchronous EF calls in an async action | Threads are blocked under load | `ToListAsync`, `AnyAsync`, `SaveChangesAsync` |
| 11 | No `CancellationToken` | Work continues after the client leaves | Pass the token through every layer |
| 12 | One product query per line | Extra database round trips | Load all product IDs in one query |
| 13 | Returns `object` and anonymous types | No typed contract | Response DTO with `ActionResult<T>` |
| 14 | Email written to logs and audit file | Personal data is exposed | Record the order ID only |
| 15 | String-built log message | Logs cannot be searched by field | Structured logging: `{OrderId}` |
| 16 | Magic strings and numbers (coupons, tax, shipping) | Rules are scattered and easy to break | Named constants and a pricing class |

## Known issues, not fixed in this piece

- Two requests can buy the last item at the same time. This needs a concurrency token.
- Any future `PROMO-yyyyMMdd` code gives 15% off. This needs stored coupons.

## What could break

If the audit write fails after the order is saved, rethrowing returns 500. The client may retry and create a duplicate order.
