# Vision Document — ArturRios.Billing.Testing

## 1. Introduction

### 1.1 Purpose

This document establishes the vision for **ArturRios.Billing.Testing**, the conformance test kit of
the `ArturRios.Billing` family. The kit is a test library: one set of contract tests that every
payment-provider package runs from its own test project, against its own stubbed API, so that every
provider behaves the way the `ArturRios.Billing` contract says.

### 1.2 Scope

The kit covers:

- the **conformance suites** — abstract xUnit test classes a provider's test project derives from;
- the **extension points** a provider implements — a fixture that registers the provider under test,
  a stub the kit programs in neutral terms, a webhook signer, and a capability declaration;
- the **checks** of every contract rule a provider could break: results instead of exceptions,
  checkouts, subscription operations, the portal and prices, webhook reading, the reference proof,
  settings and registration, logging hygiene, and billing off;
- the **test helpers** a provider would otherwise write: a programmable HTTP handler, a log capture
  and a fixed clock;
- the same for **payment gateways** (`ArturRios.Billing.Gateway`): gateway suites, a gateway fixture,
  stub and capability declaration, and the checks of every gateway rule a package could break;
- **`FakePaymentGateway`**, an in-memory gateway for billing engines' tests.

It deliberately does not:

- test a provider's own mapping to its API beyond what the contract defines — those tests stay in each
  provider's repository;
- call a real provider or company — the kit runs against stubs and fakes only;
- depend on a provider or gateway package — they depend on the kit, from their test projects only.

### 1.3 Definitions and Acronyms

| Term | Definition |
| --- | --- |
| **Contract** | `ArturRios.Billing`: `IBillingProvider`, its neutral records and enums, and its business rules. |
| **Provider** | A package implementing `IBillingProvider` for one payment service (Paddle, Polar, Stripe). |
| **Provider under test** | The provider instance a conformance test builds, registered by the provider's fixture. |
| **Conformance suite** | One of the kit's abstract test classes, grouping the checks of one area of the contract. |
| **Provider fixture** | The provider's implementation of the kit's fixture interface: registers the provider under test from the kit's settings and exposes its stub, signer and declaration. |
| **Provider stub** | The provider's stubbed API, behind the kit's stub interface, programmed with stub answers. |
| **Stub answer** | A neutral instruction to the stub: Ok, a client error with a code, a server error, a timeout, a network failure, an answer that is not what was asked, or a given raw status. |
| **Webhook signer** | The provider's implementation of the kit's signer interface: signs a webhook body at a given time, the way its payment service does. |
| **Capability declaration** | What a provider declares about the points the contract lets providers differ on: supported checkout styles, whether a checkout can be canceled, documented subscription and checkout statuses with their neutral states, and the webhook timestamp tolerance. |
| **Conformance catalog** | The plan, product and coupon codes the kit uses in every check, which the fixture maps to its provider's ids. |
| **Sentinel value** | A distinctive id, reference, key or secret the kit uses, so that its appearance in a log line can be detected. |
| **Programmable HTTP handler** | The kit's `HttpMessageHandler` that answers queued responses and records every request. |
| **Log capture** | The kit's `ILoggerProvider` that records every log line written during a test. |
| **Fixed clock** | The kit's fixed `now`, from which webhook timestamps are placed at exact distances. |
| **Rule-breaking fake** | A fake provider in the kit's own tests that breaks one contract rule on purpose, to prove the matching check fails. |

---

## 2. Problem Statement

Three providers — Paddle, Polar and Stripe — are written at different times against three different
APIs. Each is tested by its own author against its own stub. Nothing holds them to the same answers:
one may throw where another returns `Rejected`, one may read an undocumented status as `Canceled`,
one may log a subscription id. An app can only switch provider by changing a package and its settings
if every provider agrees on every outcome, state and webhook reading the contract defines. A folder of
contract tests copied into each provider would drift just as the providers would, so the owner chose a
separate package that every provider references.

On 2026-12-12 the family gained a second contract, `IPaymentGateway`, for Moneta, a billing engine
that charges through payment companies (Stripe first; Pagar.me, PagBank and PayPal later). The same
risk applies: a gateway that answers Unavailable for a decline would make Moneta fall back to another
company and charge a customer twice over. And Moneta's own tests need a company that is not one.

---

## 3. Product Position Statement

| Attribute | Description |
| --- | --- |
| **For** | Authors of `ArturRios.Billing` provider packages |
| **Who** | Need to prove their provider behaves exactly as the contract says, and keep proving it |
| **The ArturRios.Billing.Testing** | Is a conformance test library for .NET |
| **That** | Runs one shared set of contract checks against any provider, through four small extension points |
| **Unlike** | Contract tests copied into each provider, or each author's reading of the contract |
| **Our product** | Writes the contract down once as executable checks, holds each provider to its own explicit declaration, and names the rule a failing provider broke |

---

## 4. Stakeholders

| Stakeholder | Role | Concern |
| --- | --- | --- |
| Owner (Artur Rios) | Maintainer of the whole family | Providers that are interchangeable in practice, not only in their signatures. |
| Provider package authors | Implement the fixture, stub, signer and declaration | Little plumbing to write; failures that say which rule broke. |
| `ArturRios.Billing` maintainers | Own the contract | The contract's rules exist as checks, so a rule change shows where providers must follow. |
| App authors | Use providers through `IBillingProvider` | Switching provider does not change what their code sees. |

---

## 5. High-Level Architecture

```mermaid
C4Context
    title ArturRios.Billing.Testing — Context Diagram

    Person(author, "Provider author", "Writes the provider's fixture, stub, signer and declaration")
    System(kit, "ArturRios.Billing.Testing", "Conformance suites, extension points and test helpers")
    System_Ext(provider, "Provider package", "Paddle, Polar or Stripe implementation of IBillingProvider")
    System_Ext(core, "ArturRios.Billing", "The contract under test")
    System_Ext(runner, "Provider test project", "xUnit test project that derives from the suites")

    Rel(author, runner, "Writes")
    Rel(runner, kit, "Derives suites, implements extension points")
    Rel(runner, provider, "References")
    Rel(kit, provider, "Exercises through IBillingProvider")
    Rel(kit, core, "References")
    System_Ext(gw, "ArturRios.Billing.Gateway", "The gateway contract under test")
    System_Ext(gwp, "Gateway package", "Stripe's first, implementing IPaymentGateway")
    System_Ext(engine, "Billing engine tests", "Moneta's, using FakePaymentGateway")
    Rel(kit, gw, "References")
    Rel(kit, gwp, "Exercises through IPaymentGateway")
    Rel(engine, kit, "Uses the fake gateway")
```

---

## 6. Core Features

| ID | Feature | Description |
| --- | --- | --- |
| F-01 | Provider plug-in | Suites, fixture, stub, signer and capability declaration through which any provider joins the kit. |
| F-02 | Result conformance | Every operation answers Ok, Rejected or Unavailable as the contract says, and never throws. |
| F-03 | Checkout conformance | Styles, the library's own refusals, checkout state mapping and checkout cancellation. |
| F-04 | Subscription conformance | Subscription state mapping, the plan map, plan and quantity changes, cancellation and its reading. |
| F-05 | Portal and price conformance | Portal sessions and prices in the contract's shape. |
| F-06 | Webhook conformance | Signature, tolerance edges, the caller's clock, unreadable payloads and header case. |
| F-07 | Reference proof conformance | The reference travels with its proof and comes back only when the proof verifies. |
| F-08 | Settings conformance | Settings under the kit's prefix, failures that name the setting and not its value, no network at registration. |
| F-09 | Logging hygiene | No id, reference, key, secret or body in any log line. |
| F-10 | Billing-off conformance | `NullBillingProvider` behaves as billing off. |
| F-11 | Test helpers | Programmable HTTP handler, log capture and fixed clock. |
| F-12 | Gateway plug-in | The gateway fixture, stub, answers, operations and capability declaration a gateway package implements. |
| F-13 | Gateway operation conformance | Results, refusals, the Brazilian-card currency rule, idempotency keys, confirmation modes, Pix, credentials, settings and logging, for every gateway package. |
| F-14 | Gateway notification conformance | Verified, neutral notifications: accepted, refused or ignored as the contract says. |
| F-15 | Fake gateway | `FakePaymentGateway`: in memory, scripted, recording, signing, and passing the kit's own gateway suites. |

---

## 7. Domain Model Overview

```mermaid
erDiagram
    PROVIDER_TEST_PROJECT ||--|{ CONFORMANCE_SUITE : "derives one class per area"
    PROVIDER_TEST_PROJECT ||--|{ PROVIDER_FIXTURE : "supplies one per configuration"
    PROVIDER_FIXTURE ||--|| PROVIDER_STUB : exposes
    PROVIDER_FIXTURE ||--|| WEBHOOK_SIGNER : exposes
    PROVIDER_FIXTURE ||--|| CAPABILITY_DECLARATION : exposes
    PROVIDER_STUB ||--o| PROGRAMMABLE_HTTP_HANDLER : "may be built on"
    CONFORMANCE_SUITE ||--|| LOG_CAPTURE : "installs per test"
    CONFORMANCE_SUITE ||--|| FIXED_CLOCK : "reads now from"
    CONFORMANCE_SUITE }|--|| CONFORMANCE_CATALOG : "uses codes of"
    CAPABILITY_DECLARATION {
        set Styles
        bool CanCancelCheckout
        map SubscriptionStatuses
        map CheckoutStatuses
        duration WebhookTolerance
    }
```

A provider that runs the suites under more than one configuration — Stripe, under both merchant
models — supplies one fixture per configuration and derives the suites once for each.

---

## 8. Roles Hierarchy

The kit has no users or roles: it is a test library, and the provider test project that uses it holds
every capability. This section is therefore omitted.

---

## 9. Constraints

- The kit references `ArturRios.Billing` and `ArturRios.Billing.Gateway` and no provider or gateway package; providers reference the kit only from
  their test projects. The platform is defined in the
  [Technology Stack Document](Technology%20Stack%20Document.md).
- The kit's versions move on their own, independently of `ArturRios.Billing`'s; each release states
  the contract version it references.
- Using the kit means using xUnit v3, the framework its suites are written in.
- The kit runs against stubs only; no check may reach a real provider or use a live key.
- Capabilities are declared, never inferred from a stub's answers.
- Published to nuget.org from `0.1.0`.

---

## 10. Success Criteria

- The kit's own tests pass against `NullBillingProvider` and a fake provider.
- Each rule-breaking fake fails the check that names the rule it breaks.
- The Paddle, Polar and Stripe packages each derive the suites and pass them; Stripe under both merchant
  models.
- A failing check's message names the contract rule (`BR-xx` of `ArturRios.Billing`) the provider broke.
- `ArturRios.Billing.Stripe.Gateway` derives both gateway suites and passes them.
- `FakePaymentGateway` passes the kit's own gateway suites, and Moneta's tests run on it.
- `0.1.0` is listed on nuget.org.
