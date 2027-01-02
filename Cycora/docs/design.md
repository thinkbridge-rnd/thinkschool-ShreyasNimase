# Cycora: subscription billing system

## Product slice

Billing for a fictional SaaS company: choose a plan, pay, receive an invoice, renew or cancel.

Goals: never bill a period twice, and never lose a successful payment.

Out of scope: real payments, taxes, refunds, plan changes and multiple products.

## Architecture

Modular monolith with clean architecture: one codebase and one database, run as two processes.
The API handles user requests and the worker does background work.
Dependencies point inwards and `Domain` depends on nothing.

Not microservices: one developer, a short timeline, and billing changes need one database transaction.

## Bounded contexts

| Context  | Owns                           |
| -------- | ------------------------------ |
| Identity | users, roles, login            |
| Catalog  | plans and prices               |
| Billing  | subscriptions, invoices (core) |
| Payments | payment attempts, gateway      |

Contexts refer to each other by ID and talk through interfaces.

## Core aggregate: Subscription

States: `Pending`, `Active`, `PastDue`, `Suspended`, `Cancelled`.

Invariants:

- Status changes only through aggregate methods.
- The price is fixed when the customer subscribes.
- A successful payment moves `Pending`, `PastDue` or `Suspended` to `Active`.
- A declined first payment leaves the subscription `Pending`.
- Cancelling an `Active` subscription takes effect at period end, when the worker cancels it
  instead of renewing. Other states cancel at once.
- If a payment is in progress, cancellation is applied after its result is known:
  at period end if it succeeds, at once if it fails.
- A `Cancelled` subscription cannot be reactivated.

`Invoice` is a separate aggregate, unique per subscription and billing period.

## Async flows

1. Receipt: invoice marked paid and outbox row saved together, relay publishes to Service Bus,
   worker records the receipt once.
2. Renewal: worker finds due subscriptions, saves the invoice and a pending payment attempt
   together, charges, then extends the period.
3. Failure: `PastDue`, up to 3 retries (a new attempt each time), then `Suspended`.

## Failure handling

- Crash after saving: the outbox row is sent on restart.
- Duplicate message: skipped using `ProcessedMessages`.
- Payment timeout or crash: the same attempt is retried, with its attempt ID as the
  idempotency key. The gateway stores results, so it does not charge twice.
- Declined payment: the next try is a new attempt.

## Security

Customers sign in with our own JWT and refresh token. Admins sign in with Entra ID.
Customers can read only their own data.
