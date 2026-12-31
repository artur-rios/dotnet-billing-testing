# ArturRios.Billing.Testing

`ArturRios.Billing.Testing` is the conformance test kit of the `ArturRios.Billing` family: one set
of contract tests that every provider package runs against its own stubbed API. A provider's test
project references the kit, supplies what only the provider knows — how to build it, how to program
its stub, how to sign a webhook, and a declaration of what it supports — and inherits every test
that checks it behaves the way the contract says.

It holds **payment gateways** (`ArturRios.Billing.Gateway`'s `IPaymentGateway`) to their contract the
same way, and ships **`FakePaymentGateway`**, an in-memory gateway a billing engine such as Moneta tests
against instead of a payment company.

> **Status:** in development, and published: `ArturRios.Billing.Testing` is on nuget.org, at `0.4.0`.
> Every use case of the backlog is built (see [Roadmap](#roadmap)).
> The plug-in points (M-01, M-02) and the gateway checks with `FakePaymentGateway` (M-06) are built.
> The provider checks (M-03 to M-05) are built too, and ship in the next release. The operation checks (M-03):
> the billing result checks, `BillingResultConformance<TFixture>`, the checkout checks,
> `CheckoutConformance<TFixture>`, the subscription checks, `SubscriptionConformance<TFixture>`, and the
> portal and price checks, `PortalAndPriceConformance<TFixture>`. The webhook and security checks (M-04):
> the webhook reading checks, `WebhookConformance<TFixture>`, the reference proof checks,
> `ReferenceProofConformance<TFixture>`, and the logging check, which is no suite of its own: every check of every
> provider suite ends with it, and fails when the provider logged an id, a reference, a key, a secret or a body the
> kit used. And the settings and billing-off checks (M-05): the settings and registration checks,
> `SettingsConformance<TFixture>`, and the billing-off checks, `BillingOffConformance`, a concrete suite that
> holds `NullBillingProvider` to billing off with no fixture to supply.

## What it does

- Checks every rule of the contract a provider could break: results instead of exceptions, webhook
  authentication and reading, the reference proof, the neutral states, checkout cancellation, the
  plan map, settings, and the ban on logging ids and secrets.
- Defines the extension points a provider implements: a factory that builds the provider under test,
  a **stub** the kit programs in neutral terms ("answer the next checkout call with a 4xx and this
  error code", "time out", "report this subscription status"), a webhook signer, and a **capability
  declaration**.
- Checks each provider against its own declaration: the checkout styles it supports, whether it can
  cancel a checkout, which subscription and checkout statuses it documents, and its webhook
  timestamp tolerance.
- Ships the test helpers every provider would otherwise write: a programmable `HttpMessageHandler` a
  provider can build its stub on, a log capture that fails on ids and secrets, and a fixed clock.
- Holds `NullBillingProvider` to the expectations for billing off.

## What it doesn't do

- Test a provider's own mapping to its API beyond what the contract defines: those tests stay in
  each provider's repository.
- Call a real provider. The kit runs against stubs only.
- Depend on a provider package. Providers depend on the kit, from their test projects only.

## Family

The kit belongs to the `ArturRios.Billing` family, on Forgejo:

| Repository | Package | Role |
|---|---|---|
| [`dotnet-billing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing) | `ArturRios.Billing` | The provider contract: interface, neutral types, null provider and shared helpers |
| [`dotnet-billing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing) | `ArturRios.Billing.Gateway` | The payment-gateway contract a billing engine (Moneta) uses to move money |
| [`dotnet-billing-testing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing) | `ArturRios.Billing.Testing` | The conformance kit every provider's and gateway's tests run, and the fake gateway |
| [`dotnet-billing-paddle`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-paddle) | `ArturRios.Billing.Paddle` | Paddle Billing, merchant of record; extracted from Heimdall |
| [`dotnet-billing-polar`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-polar) | `ArturRios.Billing.Polar` | Polar, merchant of record |
| [`dotnet-billing-stripe`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) | `ArturRios.Billing.Stripe` | Stripe Billing, as the seller or with Managed Payments |
| [`dotnet-billing-stripe`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) | `ArturRios.Billing.Stripe.Gateway` | Stripe behind the payment-gateway contract |
| [`dotnet-billing-moneta`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta) | `ArturRios.Billing.Moneta` | Moneta, the owner's billing engine, behind the provider contract |

They are built in this order (decided on 2026-12-12, see the
[Stripe-first billing design](https://git.techcraftsmen.net/artur-rios/moneta-docs/src/branch/develop/docs/superpowers/specs/2026-12-12-stripe-first-billing-design.md)):

1. `dotnet-billing`'s two packages;
2. this kit;
3. the Stripe gateway package;
4. Moneta;
5. `ArturRios.Billing.Moneta`;
6. Heimdall.

The Paddle, Polar and Stripe Billing provider packages come after.

## Specifications

The package is specified before it is built. Start with the `initial/` documents for context, then
the `requirements/` documents for the normative detail.

| Document | What's in it |
|---|---|
| [Brainstorm](docs/initial/Brainstorm.md) | The original free-form notes this package grew from. |
| [Project Overview](docs/initial/Project%20Overview.md) | What the package is, who it's for, and how success is measured. |
| [Technology Stack](docs/initial/Technology%20Stack.md) | The informal stack decisions. |
| [Workflow](docs/initial/Workflow.md) | How one use case is delivered, step by step. |
| [Business Rules](docs/initial/Business%20Rules.md) | Domain entities, relationships, and the `BR-xx` rules. |
| [Vision Document](docs/requirements/Vision%20Document.md) | Stakeholders, positioning, and the `F-xx` features. |
| [System Requirements Document](docs/requirements/System%20Requirements%20Document.md) | The `FR-<AREA>-xx` and `NFR-xx` requirements, the public API, and traceability. |
| [Use Case Specification Document](docs/requirements/Use%20Case%20Specification%20Document.md) | The `UC-xx` use cases, their flows, and their `AF-xx` alternatives. |
| [Development Workflow Document](docs/requirements/Development%20Workflow%20Document.md) | The normative branch pattern, issue lifecycle, and Definition of Done. |
| [Testing Specification Document](docs/requirements/Testing%20Specification%20Document.md) | How tests are written, named, and run. |
| [Technology Stack Document](docs/requirements/Technology%20Stack%20Document.md) | The single source of truth for every technology and version. |
| [Operations & Infrastructure Document](docs/requirements/Operations%20%26%20Infrastructure%20Document.md) | Layout, configuration, logging, CI, and the `IR-xx` platform requirements. |

## Installation

Prerequisites: the .NET SDK listed in the [Technology Stack
Document](docs/requirements/Technology%20Stack%20Document.md).

Add the package from nuget.org:

```bash
dotnet add package ArturRios.Billing.Testing
```

Add it to a provider's **test project** only, never to the provider package itself. The provider
implements `IBillingProviderFixture` — how to build it, its stub, its webhook signer and its
capability declaration — and its test classes derive from the kit's suites, such as
`CheckoutConformance<TFixture>` and `WebhookConformance<TFixture>`, inheriting every check.
`BillingOffConformance` needs no fixture: a test project derives it with an empty class, and it holds
`ArturRios.Billing`'s `NullBillingProvider` to billing off. The kit
also ships `ProgrammableHttpHandler`, `LogCapture`, `FixedClock` and `Sentinels`, the helpers a
provider's stub and tests are built on. The [System Requirements
Document](docs/requirements/System%20Requirements%20Document.md) lists the whole public API.

## Testing

To work on the package itself, clone it from Forgejo:

```bash
git clone https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing.git
cd dotnet-billing-testing
```

`dotnet test src/ArturRios.Billing.Testing.sln` runs the suite described in the [Testing
Specification Document](docs/requirements/Testing%20Specification%20Document.md):

```bash
dotnet test src/ArturRios.Billing.Testing.sln
```

Every test carries a `Category` trait, so each kind can be run on its own:

| Kind | Command |
|---|---|
| Unit | `dotnet test src/ArturRios.Billing.Testing.sln --filter "Category=Unit"` |

The suite covers unit tests, each check proven against a conforming fake provider and against one
that breaks its rule on purpose. Every use case is expected to ship with its tests before its pull
request is opened.

## Roadmap

| Milestone | Delivers | Depends on | Issues | Status |
|---|---|---|---|---|
| [M-01 — Foundation](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/104) | The repository, solution, test project, CI scripts, `yggdrasil.yml` and documentation site (IR-01 to IR-12). | — | 1 | 1 / 1 closed |
| [M-02 — Plugging in](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/105) | A provider's test project can plug in — fixture, stub, signer and capability declaration — on the kit's helpers. | M-01 | 2 | 2 / 2 closed |
| [M-03 — Operation checks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/106) | The kit checks a provider's results, checkouts, subscription operations, portal and prices. | M-01, M-02 | 4 | 4 / 4 closed |
| [M-04 — Webhook and security checks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/107) | The kit checks webhook reading, the reference proof, and that no id or secret is logged. | M-01, M-02 | 3 | 3 / 3 closed |
| [M-05 — Settings and billing off](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/108) | The kit checks settings and registration, and holds `NullBillingProvider` to billing off. | M-01, M-02 | 2 | 2 / 2 closed |
| [M-06 — Gateway checks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/132) | A gateway package's test project can plug in and is held to the gateway contract, and a billing engine's tests can use `FakePaymentGateway`. | M-01, M-02 | 4 | 4 / 4 closed |

The counts are as of the last use case of the backlog, UC-10. The milestone pages on Forgejo are the
live view.

## Backlog

### M-01 — Foundation

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#1](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/1) | Project scaffold and initial infrastructure | [Operations & Infrastructure](docs/requirements/Operations%20%26%20Infrastructure%20Document.md) | done |

### M-02 — Plugging in

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#2](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/2) | UC-01 — Plug a provider into the kit | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#3](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/3) | UC-11 — Provide the test helpers | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-03 — Operation checks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#4](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/4) | UC-02 — Check billing results | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#5](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/5) | UC-03 — Check checkouts | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#6](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/6) | UC-04 — Check subscription operations | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#7](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/7) | UC-05 — Check the portal and prices | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-04 — Webhook and security checks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#8](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/8) | UC-06 — Check webhook reading | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#9](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/9) | UC-07 — Check the reference proof | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#10](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/10) | UC-09 — Check logging hygiene | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-05 — Settings and billing off

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#11](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/11) | UC-08 — Check settings and registration | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#12](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/12) | UC-10 — Check billing off | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-06 — Gateway checks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#14](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/14) | UC-12 — Plug a gateway into the kit | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#15](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/15) | UC-13 — Check gateway operations | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#16](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/16) | UC-14 — Check gateway notifications | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#17](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/17) | UC-15 — Use the fake gateway | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

## Contributing

One use case = one branch = one issue = one pull request. The full process — branch naming, issue
status lifecycle, the testing gate, and the Definition of Done — is in the [Development Workflow
Document](docs/requirements/Development%20Workflow%20Document.md).

The home of this repository is Forgejo, at
https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing. A GitHub mirror, when there is one,
is read-only.

## Versioning

Releases follow [Semantic Versioning](https://semver.org/), starting at `0.1.0`, and notable changes
are recorded in `CHANGELOG.md` ([Keep a Changelog](https://keepachangelog.com/)). A release is
published to nuget.org as `ArturRios.Billing.Testing` by the owner's version tag.

## Legal Details

This project is licensed under the [Artur Rios Attribution License](LICENSE). It is free and open source: you may view, use, fork, modify, and extend it,
provided you credit the author, Artur Rios, with a link to
[artur-rios.tech](https://artur-rios.tech) or
[github.com/artur-rios](https://github.com/artur-rios).
