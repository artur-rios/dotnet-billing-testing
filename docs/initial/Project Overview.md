# Project Overview — ArturRios.Billing.Testing

## What This Is

`ArturRios.Billing.Testing` is the conformance test kit of the `ArturRios.Billing` family: one set of
contract tests that every provider package runs against its own stubbed API. A provider's test project
references the kit, supplies what only the provider knows — how to build it, how to program its stub,
how to sign a webhook, and a declaration of what it supports — and inherits every test that checks it
behaves the way the contract says.

## The Problem

Three providers (Paddle, Polar, Stripe), written at different times against three different APIs, will
drift apart unless something checks them the same way. An app can only switch provider without its code
noticing if the providers agree on every outcome, state and webhook reading the contract defines. A test
folder each provider copies would drift just like the providers, so the owner chose a separate package.

## Who It's For

| Consumer | What it needs |
|---|---|
| **The provider packages** (`dotnet-billing-paddle`, `-polar`, `-stripe`) | The conformance tests to inherit, the extension points to implement, and the shared test helpers. |
| **Future provider packages** | The same, so a new provider is held to the contract from its first test. |
| **`ArturRios.Billing`** | A place where the contract's rules are written down as executable checks. |

## What It Does

- Checks every rule of the contract a provider could break: results instead of exceptions, webhook
  authentication and reading, the reference proof, the neutral states, checkout cancellation, the plan
  map, settings, and the ban on logging ids and secrets.
- Defines the extension points a provider implements: a factory that builds the provider under test, a
  **stub** the kit programs in neutral terms ("answer the next checkout call with a 4xx and this error
  code", "time out", "report this subscription status"), a webhook signer, and a **capability
  declaration**.
- Checks each provider against its own declaration: the checkout styles it supports, whether it can
  cancel a checkout, which subscription and checkout statuses it documents, and its webhook timestamp
  tolerance.
- Ships the test helpers every provider would otherwise write: a programmable `HttpMessageHandler` a
  provider can build its stub on, a log capture that fails on ids and secrets, and a fixed clock.
- Holds `NullBillingProvider` to the expectations for billing off.
- Does the same for **payment gateways** (`ArturRios.Billing.Gateway`): gateway suites, a gateway fixture,
  stub and capability declaration, so every gateway package (Stripe's first) is held to the gateway
  contract's results, refusals, the Brazilian-card currency rule, idempotency keys and notifications.
- Ships **`FakePaymentGateway`**, an in-memory, scripted gateway that records its calls and signs its
  notifications, for billing engines such as Moneta to test against without a company.

## What It Doesn't Do

- Test a provider's own mapping to its API beyond what the contract defines: those tests stay in each
  provider's repository.
- Call a real provider or company. The kit runs against stubs and fakes only.
- Depend on a provider or gateway package. They depend on the kit, from their test projects only.

## How Success Is Measured

- The kit's own tests pass against `NullBillingProvider` and a small fake provider.
- The Paddle, Polar and Stripe packages each run the kit from their test projects and pass it; Stripe
  under both of its merchant models.
- A provider that breaks a contract rule fails a kit test that names the rule.
- `0.1.0` is published on nuget.org; the kit's versions move on their own, independently of
  `ArturRios.Billing`'s.
