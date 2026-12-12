# ArturRios.Billing.Testing — brainstorm

> Status: **idea only, no code yet.** Written on 2026-12-10 by Claude, at the owner's request, from
> `dotnet-billing/docs/initial/Brainstorm.md` (its "conformance test kit" scope item and open question 4)
> and from the owner's answers to that brainstorm's open questions, given the same day. Read
> `dotnet-billing/docs/initial/Brainstorm.md` first: it describes the whole family and the contract this
> package tests.

## The idea

`ArturRios.Billing.Testing` is a **conformance test kit** for `ArturRios.Billing`: one set of contract
tests that every provider package runs against its own stubbed HTTP. A provider package references the
kit from its test project, supplies the few things only it knows — how to build its provider, how to
make its stub answer, and how to sign a webhook the way its provider does — and inherits every test
that checks it behaves the way the contract says.

| Repository | Package | Role |
|---|---|---|
| `dotnet-billing` | `ArturRios.Billing` | The contract |
| `dotnet-billing-testing` (this one) | `ArturRios.Billing.Testing` | The conformance kit, a test-only dependency |
| `dotnet-billing-paddle` | `ArturRios.Billing.Paddle` | Paddle, runs the kit |
| `dotnet-billing-polar` | `ArturRios.Billing.Polar` | Polar, runs the kit |
| `dotnet-billing-stripe` | `ArturRios.Billing.Stripe` | Stripe, runs the kit, under both merchant models |

## Why

- Three providers, written at different times, against three different APIs, will drift apart unless
  something checks them the same way. The core brainstorm's example: a rejected call must be
  `Rejected`, not an exception, in every provider.
- An app must be able to switch provider without its code noticing. That is only true if the providers
  agree on every outcome, state and reading the contract defines. The kit is where that agreement is
  written down as tests.
- The owner chose a **separate package** over a folder each provider copies (2026-12-10): a copied
  folder drifts just like the providers would.

## Decisions already taken (2026-12-10)

From the owner's answers to the core brainstorm's open questions. They shape what the kit checks:

1. The correlation id is a `string Reference`, and **signing it is a library feature for every
   provider**: an event carries a reference only when its proof verifies.
2. **One-off payments** are in the contract, beside subscriptions.
3. **Trials, quantities (seats) and coupons** are in the first version.
4. The kit is a **separate package**, in this repository.
5. Every package is **published to nuget.org from `0.1.0`**, the kit included.
6. Only the billing libraries are worked on here; apps move onto them in their own sessions.
7. **Both checkout styles**, hosted and embedded, are offered; the app chooses.
8. The neutral subscription state covers **every status the providers document** (Incomplete,
   IncompleteExpired, Trialing, TrialEnded, Active, PastDue, Unpaid, Paused, Canceled), plus Unknown
   for an undocumented one, the raw status, and whether the subscription cancels at period end.
9. Cancelling a checkout **reports what happened**: Canceled, AlreadyExpired, AlreadyPaid, or
   NotCancelable with the expiry. Polar, which cannot cancel a checkout, must say so and say when it
   expires.
10. Stripe supports **both merchant models**, direct and Managed Payments; the app chooses.
11. Everything above is in the **first version** of every package.

## What the kit checks

Candidates, each one a rule of the core's business rules that a provider could break:

- **Results, not exceptions:** a 4xx-class answer is `Rejected` with the provider's error code; a
  5xx-class answer, a timeout, a network failure or an answer that is not what was asked is
  `Unavailable`; nothing throws.
- **Webhooks:** a wrong signature, a stale or future timestamp beyond the tolerance, or a missing header
  is `Invalid`; an authentic but malformed payload is `Unreadable`; header names are matched in any
  case; the check uses the `now` passed in.
- **Reference proof:** an event carries the reference only when its proof verifies; a missing, wrong or
  malformed proof carries none.
- **States:** every status the provider documents maps to its neutral state; an undocumented one is
  `Unknown`, and asking whether such a subscription is canceled is `Unavailable`; the raw status is
  kept.
- **Checkout cancellation:** each outcome the provider can produce is reported as the contract says.
- **Plan map:** a provider id not in the map is reported with no plan code.
- **Settings:** settings are read under the app's prefix; a missing or wrong one fails start-up naming
  the setting and never its value; registering makes no network call.
- **No logging of ids or secrets:** with a log capture in place, no customer id, subscription id,
  checkout id, reference, key, secret or body appears in any log line.
- **`NullBillingProvider`** passes the kit's expectations for billing off: every call `Unavailable`,
  every webhook `Invalid`.

## Scope

**In:**
- The conformance tests, as a library a provider's test project inherits from.
- The extension points a provider implements: building its provider under test with given settings,
  programming its stubbed API's answers in neutral terms, and producing signed sample webhooks.
- Shared test helpers the providers would otherwise each write: a fixed clock, a log capture that
  fails on ids and secrets, and a stub HTTP handler.

**Out:**
- Any provider's own tests of its API mapping; they stay in each provider's repository.
- Calls to a real provider. The kit runs against stubs only.

## Design notes and constraints

- **Test framework:** xUnit v3, like every `ArturRios.*` library; the kit's tests are abstract test
  classes a provider's test project derives from. Using the kit therefore means using xUnit.
- **Naming:** Given-When-Then, as in `dotnet-jwt`.
- **Target framework:** .NET 10, like the rest of the family.
- **The kit depends on the contract, never on a provider.** A provider depends on the kit only from its
  test project.

## Open questions

1. **Versioning:** does the kit's version follow `ArturRios.Billing`'s (`0.1.0` tests `0.1.0`), or move
   on its own?
2. **Stubbing:** does the kit ship one stub HTTP handler that every provider programs, or does each
   provider keep its own stub (Paddle already has `PaddleStub`) behind an interface the kit defines?
3. **Optional capabilities:** if a provider cannot do something the contract allows (Polar cannot
   cancel a checkout), does the provider declare it so the kit expects the matching outcome, or does
   the kit expect it from the provider's stub answers alone?

## Suggested plan

1. `dotnet-billing` first: the contract the kit tests.
2. **This repository:** scaffold it like `dotnet-jwt`, write the kit, and prove it against
   `NullBillingProvider` and a small fake provider in its own tests. Release `0.1.0`.
3. `dotnet-billing-paddle`, then `dotnet-billing-polar` and `dotnet-billing-stripe`: each runs the kit
   from its test project.

## Instructions for the next session

1. Read `dotnet-billing/docs/initial/Brainstorm.md` first: its conventions, Forgejo and CI notes apply
   here too. This repository's home is <https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing>.
2. Start only after `ArturRios.Billing` has a version the kit can reference.
3. Ask the open questions above. Don't guess the answers into code.
4. Keep this file as the record of the starting point. Write decisions into `CHANGELOG.md`, the README
   and the docs site, not here.

## Decided on 2026-12-12

Billing starts with Stripe, run by Moneta, the owner's own billing engine, built on the family (see the
[Stripe-first billing design](https://git.techcraftsmen.net/artur-rios/moneta-docs/src/branch/develop/docs/superpowers/specs/2026-12-12-stripe-first-billing-design.md)). `ArturRios.Billing` gained a second package,
`ArturRios.Billing.Gateway`, with `IPaymentGateway`: what an engine that owns its subscriptions needs
from a payment company. The kit follows:

- **Gateway suites.** `PaymentGatewayConformance<TFixture>` and `GatewayNotificationConformance<TFixture>`,
  with a gateway fixture, stub and capability declaration built like the provider ones. Every gateway
  package (Stripe first) runs them.
- **A fake gateway.** `FakePaymentGateway`, in memory, scripted, recording its calls and signing its
  notifications, so Moneta's tests need no company, and two fakes test fallback.
- **Prices in several currencies.** The price checks expect one amount per declared currency.
- **Build order:** the kit is second, after `dotnet-billing`'s two packages, and before the Stripe gateway.

