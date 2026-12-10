# ArturRios.Billing.Testing

`ArturRios.Billing.Testing` is the conformance test kit of the `ArturRios.Billing` family: one set
of contract tests that every provider package runs against its own stubbed API. A provider's test
project references the kit, supplies what only the provider knows — how to build it, how to program
its stub, how to sign a webhook, and a declaration of what it supports — and inherits every test
that checks it behaves the way the contract says.

> **Status:** specification complete, implementation not started. There is no code yet: this
> repository holds the specification, and `ArturRios.Billing.Testing` is not on nuget.org until
> its first release, `0.1.0`.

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

`ArturRios.Billing` is one package of five, each in its own repository on Forgejo:

| Repository | Package | Role |
|---|---|---|
| [`dotnet-billing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing) | `ArturRios.Billing` | The contract: interface, neutral types, null provider and shared helpers |
| [`dotnet-billing-testing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing) | `ArturRios.Billing.Testing` | The conformance kit every provider's tests run |
| [`dotnet-billing-paddle`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-paddle) | `ArturRios.Billing.Paddle` | Paddle Billing, merchant of record; extracted from Heimdall |
| [`dotnet-billing-polar`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-polar) | `ArturRios.Billing.Polar` | Polar, merchant of record |
| [`dotnet-billing-stripe`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) | `ArturRios.Billing.Stripe` | Stripe, as the seller or with Managed Payments |

They are built in that order: the contract first, then the conformance kit, then the Paddle package,
which sets the pattern, and then Polar and Stripe.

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

Once `0.1.0` is published, add the package from nuget.org:

```bash
dotnet add package ArturRios.Billing.Testing
```

Add it to a provider's **test project** only, never to the provider package itself. The provider
implements `IBillingProviderFixture` — how to build it, its stub, its webhook signer and its
capability declaration — and its test classes derive from the kit's suites, such as
`CheckoutConformance<TFixture>` and `WebhookConformance<TFixture>`, inheriting every check. The kit
also ships `ProgrammableHttpHandler`, `LogCapture` and `FixedClock`, the helpers a provider's stub
and tests are built on. The [System Requirements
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
| [M-01 — Foundation](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/104) | The repository, solution, test project, CI scripts, `yggdrasil.yml` and documentation site (IR-01 to IR-12). | — | 1 | 0 / 1 closed |
| [M-02 — Plugging in](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/105) | A provider's test project can plug in — fixture, stub, signer and capability declaration — on the kit's helpers. | M-01 | 2 | 0 / 2 closed |
| [M-03 — Operation checks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/106) | The kit checks a provider's results, checkouts, subscription operations, portal and prices. | M-01, M-02 | 4 | 0 / 4 closed |
| [M-04 — Webhook and security checks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/107) | The kit checks webhook reading, the reference proof, and that no id or secret is logged. | M-01, M-02 | 3 | 0 / 3 closed |
| [M-05 — Settings and billing off](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/milestone/108) | The kit checks settings and registration, and holds `NullBillingProvider` to billing off. | M-01, M-02 | 2 | 0 / 2 closed |

The counts are as of when the milestones were created. The milestone pages on Forgejo are the live
view.

## Backlog

### M-01 — Foundation

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#1](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/1) | Project scaffold and initial infrastructure | [Operations & Infrastructure](docs/requirements/Operations%20%26%20Infrastructure%20Document.md) | open |

### M-02 — Plugging in

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#2](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/2) | UC-01 — Plug a provider into the kit | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#3](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/3) | UC-11 — Provide the test helpers | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |

### M-03 — Operation checks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#4](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/4) | UC-02 — Check billing results | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#5](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/5) | UC-03 — Check checkouts | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#6](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/6) | UC-04 — Check subscription operations | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#7](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/7) | UC-05 — Check the portal and prices | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |

### M-04 — Webhook and security checks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#8](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/8) | UC-06 — Check webhook reading | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#9](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/9) | UC-07 — Check the reference proof | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#10](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/10) | UC-09 — Check logging hygiene | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |

### M-05 — Settings and billing off

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#11](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/11) | UC-08 — Check settings and registration | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |
| [#12](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/issues/12) | UC-10 — Check billing off | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | open |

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

This project is licensed under the Artur Rios Attribution License, whose `LICENSE` file arrives with
the foundation issue. It is free and open source: you may view, use, fork, modify, and extend it,
provided you credit the author, Artur Rios, with a link to
[artur-rios.tech](https://artur-rios.tech) or
[github.com/artur-rios](https://github.com/artur-rios).
