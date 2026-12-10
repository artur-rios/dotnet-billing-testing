# System Requirements Document — ArturRios.Billing.Testing

## 1. Introduction

### 1.1 Purpose

This document specifies the functional and non-functional requirements for
**ArturRios.Billing.Testing**, the conformance test kit of the `ArturRios.Billing` family.

The concrete technology stack — platform and language versions, libraries and tooling — is defined in
the [Technology Stack Document](Technology%20Stack%20Document.md). This document states requirements
and refers to that one for specific technologies and versions rather than restating them.

Throughout, **"the system"** is the kit. A requirement phrased "the system shall check that the
provider …" means the kit contains a conformance test that passes when the provider under test behaves
that way and fails, naming the contract rule, when it does not. Rule ids written `core BR-xx` are the
business rules of `ArturRios.Billing` (its `docs/initial/Business Rules.md`); plain `BR-xx` ids are the
kit's own ([Business Rules](../initial/Business%20Rules.md)).

### 1.2 Scope

The kit covers eleven areas: the provider plug-in points, billing results, checkouts, subscription
operations, the portal and prices, webhook reading, the reference proof, settings and registration,
logging hygiene, billing off, and the shipped test helpers.

### 1.3 Definitions

| Term | Definition |
| --- | --- |
| **Check** | One conformance test in a suite. |
| **Library refusal** | A `Rejected` result carrying one of `ArturRios.Billing`'s own `billing.` error codes (`BillingErrorCodes`), produced before any call to the provider's API. |
| **Stub call** | One request the provider under test made to its stub, as the stub records it. |
| **Configuration** | One fixture with its settings; a provider may run the suites under several. |
| **Kit prefix** | The settings prefix the kit chooses for a test and hands to the fixture. |

The domain terms (suite, fixture, stub, stub answer, signer, capability declaration, conformance
catalog, sentinel value, helpers) are defined in the [Vision Document](Vision%20Document.md) §1.3.

---

## 2. System Overview

```mermaid
graph LR
    subgraph Clients
        TP[Provider test project]
        KT[Kit's own test project]
    end

    subgraph ArturRios.Billing.Testing
        SU[Conformance suites]
        XP[Extension points<br/>fixture · stub · signer · declaration]
        HL[Helpers<br/>HTTP handler · log capture · fixed clock]
    end

    subgraph Infrastructure
        CORE[ArturRios.Billing]
        PUT[Provider under test]
        STUB[Provider stub]
    end

    TP --> SU
    TP --> XP
    KT --> SU
    SU --> XP
    SU --> HL
    SU --> PUT
    SU --> CORE
    PUT --> STUB
    STUB -.-> HL
```

---

## 3. Functional Requirements

### 3.1 Provider Plug-in (PL)

| ID | Requirement |
| --- | --- |
| FR-PL-01 | The system shall provide one abstract conformance suite class per area of §3.2 to §3.10, generic over the provider's fixture type, for a provider's test project to derive from. |
| FR-PL-02 | The system shall define a fixture interface through which the provider registers its provider under test into a service collection, from a settings reader and the kit prefix the kit gives. |
| FR-PL-03 | The system shall define a stub interface that the kit programs only with neutral stub answers and that reports the stub calls it received. |
| FR-PL-04 | The system shall define a webhook signer interface that returns the signature headers for a given body at a given time. |
| FR-PL-05 | The system shall define a capability declaration holding the supported checkout styles, whether a checkout can be canceled, the documented subscription statuses with their neutral states, the documented checkout statuses with their neutral states, and the webhook timestamp tolerance. |
| FR-PL-06 | The system shall fail a suite, naming the fault, when its capability declaration lists a status twice, declares no checkout style, or declares a tolerance that is not greater than zero. |
| FR-PL-07 | The system shall read every capability-dependent expectation from the capability declaration and never from the stub's answers. |
| FR-PL-08 | The system shall define a conformance catalog — a subscription plan with monthly and yearly cycles, a one-off product and a coupon — whose codes the fixture maps to its provider's ids in its settings. |
| FR-PL-09 | The system shall let one test project derive each suite more than once, each derivation with its own fixture type, and run every derivation independently. |
| FR-PL-10 | The system shall name, in every check's display name or failure message, the `ArturRios.Billing` business rule the check enforces. |
| FR-PL-11 | The system shall be a package that references `ArturRios.Billing` and no provider package. |
| FR-PL-12 | The system shall state, in each release's CHANGELOG entry, the `ArturRios.Billing` version it references. |
| FR-PL-13 | The system shall route every request the provider under test makes through the fixture's stub, so no check reaches a real provider. |

### 3.2 Billing Results (RS)

| ID | Requirement |
| --- | --- |
| FR-RS-01 | The system shall check that every provider operation answers `Ok` with its value when the stub answers Ok. |
| FR-RS-02 | The system shall check that every provider operation answers `Rejected`, carrying the stub's error code, when the stub answers a client error with that code. |
| FR-RS-03 | The system shall check that every provider operation answers `Unavailable` when the stub answers a server error. |
| FR-RS-04 | The system shall check that every provider operation answers `Unavailable` when the stub times out. |
| FR-RS-05 | The system shall check that every provider operation answers `Unavailable` when the stub fails at the network. |
| FR-RS-06 | The system shall check that every provider operation answers `Unavailable` when the stub's answer is not what was asked. |
| FR-RS-07 | The system shall check that no provider operation throws for any stub answer. |

### 3.3 Checkouts (CK)

| ID | Requirement |
| --- | --- |
| FR-CK-01 | The system shall check that a checkout in a declared hosted style returns a session with a `Url`. |
| FR-CK-02 | The system shall check that a checkout in a declared embedded style returns a session with a `Url` or a `ClientSecret`. |
| FR-CK-03 | The system shall check that a checkout in a style the provider does not declare is `Rejected` with `billing.style_not_supported`, with no stub call. |
| FR-CK-04 | The system shall check that a checkout whose coupon code is not in the coupon map is `Rejected` with `billing.unknown_coupon`, with no stub call. |
| FR-CK-05 | The system shall check that a checkout whose reference is longer than 200 characters is `Rejected` with `billing.reference_too_long`, with no stub call. |
| FR-CK-06 | The system shall check that a checkout whose quantity is below one is `Rejected` with `billing.quantity_invalid`, with no stub call. |
| FR-CK-07 | The system shall check that a checkout whose plan or product code is not in the plan map is `Rejected` with `billing.unknown_plan` or `billing.unknown_product`, with no stub call. |
| FR-CK-08 | The system shall check that every declared checkout status read through `GetCheckoutStateAsync` maps to its declared neutral state and keeps the raw status. |
| FR-CK-09 | The system shall check that a checkout status outside the declaration answers `Unavailable`. |
| FR-CK-10 | The system shall check that a provider declared able to cancel answers `Canceled` when an open checkout is canceled. |
| FR-CK-11 | The system shall check that a provider declared unable to cancel answers `NotCancelable`, with the checkout's expiry, when an open checkout is canceled. |
| FR-CK-12 | The system shall check that canceling an expired checkout answers `AlreadyExpired`. |
| FR-CK-13 | The system shall check that canceling a paid checkout answers `AlreadyPaid`. |

### 3.4 Subscription Operations (SU)

| ID | Requirement |
| --- | --- |
| FR-SU-01 | The system shall check that every declared subscription status, read from a signed subscription event, maps to its declared neutral state and keeps the raw status. |
| FR-SU-02 | The system shall check that a subscription status outside the declaration, read from a signed event, maps to `Unknown` and keeps the raw status. |
| FR-SU-03 | The system shall check that `GetSubscriptionStateAsync` answers `Canceled` for a declared status whose neutral state is `Canceled`, and `NotCanceled` for every other declared status. |
| FR-SU-04 | The system shall check that `GetSubscriptionStateAsync` answers `Unavailable` for a status outside the declaration. |
| FR-SU-05 | The system shall check that a subscription whose provider id is not in the plan map is reported with no plan code. |
| FR-SU-06 | The system shall check that a subscription scheduled to cancel at a given time is reported with `CancelsAtPeriodEnd` set and `CancelsAt` equal to that time. |
| FR-SU-07 | The system shall check that `ChangePlanAsync` to a plan code not in the plan map is `Rejected` with `billing.unknown_plan`, with no stub call. |
| FR-SU-08 | The system shall check that `ChangeQuantityAsync` to a quantity below one is `Rejected` with `billing.quantity_invalid`, with no stub call. |
| FR-SU-09 | The system shall check that `CancelSubscriptionAsync` answers `Ok` when the stub accepts the cancellation. |

### 3.5 Portal and Prices (PP)

| ID | Requirement |
| --- | --- |
| FR-PP-01 | The system shall check that `CreatePortalSessionAsync` answers `Ok` with an absolute URI when the stub accepts. |
| FR-PP-02 | The system shall check that `GetPricesAsync` returns one price for each cycle of the catalog plan and one for the catalog product, under the catalog's codes. |
| FR-PP-03 | The system shall check that every price is a whole amount of minor units with a three-letter ISO 4217 currency code, and that the one-off product's price has no cycle. |

### 3.6 Webhook Reading (WH)

| ID | Requirement |
| --- | --- |
| FR-WH-01 | The system shall check that a webhook signed by the signer at the fixed clock's `now` reads as an event. |
| FR-WH-02 | The system shall check that a webhook whose signature was made with another secret reads `Invalid`. |
| FR-WH-03 | The system shall check that a webhook with no signature header reads `Invalid`. |
| FR-WH-04 | The system shall check that a webhook signed one second more than the declared tolerance before `now` reads `Invalid`. |
| FR-WH-05 | The system shall check that a webhook signed one second more than the declared tolerance after `now` reads `Invalid`. |
| FR-WH-06 | The system shall check that a webhook signed exactly the declared tolerance before, or after, `now` reads as an event. |
| FR-WH-07 | The system shall check that an authentic webhook whose payload is malformed reads `Unreadable`. |
| FR-WH-08 | The system shall check that a webhook reads the same whether its header names are in lower, upper or mixed case. |
| FR-WH-09 | The system shall check that a webhook signed at a `now` far from the system clock reads as an event when that `now` is passed, proving the reading uses the caller's time. |
| FR-WH-10 | The system shall check that reading a webhook never throws, for any body or headers the kit sends. |

### 3.7 Reference Proof (RF)

| ID | Requirement |
| --- | --- |
| FR-RF-01 | The system shall check that a checkout sends its reference together with a proof that `ReferenceProof` verifies under the fixture's webhook secret. |
| FR-RF-02 | The system shall check that an event carrying a reference with its valid proof reports that reference. |
| FR-RF-03 | The system shall check that an event carrying a reference without a proof reports no reference. |
| FR-RF-04 | The system shall check that an event carrying a malformed proof reports no reference. |
| FR-RF-05 | The system shall check that an event carrying a proof of another reference, or under another secret, reports no reference. |
| FR-RF-06 | The system shall check that a provider registered with non-default `ReferenceProofOptions` signs and verifies with that label and those field names. |

### 3.8 Settings and Registration (ST)

| ID | Requirement |
| --- | --- |
| FR-ST-01 | The system shall check that the provider registers from settings under the kit prefix, and does not read the same settings without it. |
| FR-ST-02 | The system shall check that registration fails, naming the setting, when any one required setting is missing. |
| FR-ST-03 | The system shall check that no registration failure message contains the value of any setting. |
| FR-ST-04 | The system shall check that registration makes no stub call. |
| FR-ST-05 | The system shall check that the provider's `Name` is a non-empty lowercase identifier usable as a URL path segment. |

### 3.9 Logging Hygiene (LG)

| ID | Requirement |
| --- | --- |
| FR-LG-01 | The system shall install its log capture into the provider under test's logging in every check. |
| FR-LG-02 | The system shall use sentinel values for every customer id, subscription id, checkout id, reference, key and secret it gives the provider or its stub. |
| FR-LG-03 | The system shall fail a check when any captured log line — message, arguments, scopes or exception text — contains a sentinel value or a request or response body the check used. |

### 3.10 Billing Off (NB)

| ID | Requirement |
| --- | --- |
| FR-NB-01 | The system shall check that `NullBillingProvider` answers `Unavailable` to every operation. |
| FR-NB-02 | The system shall check that `NullBillingProvider` reads every webhook as `Invalid`. |
| FR-NB-03 | The system shall ship a concrete billing-off suite that runs against `NullBillingProvider` with no fixture to supply. |

### 3.11 Test Helpers (HL)

| ID | Requirement |
| --- | --- |
| FR-HL-01 | The system shall provide a programmable `HttpMessageHandler` that answers queued responses, matched by method and path, with a status and a body. |
| FR-HL-02 | The system shall let the programmable handler simulate a timeout and a network failure. |
| FR-HL-03 | The system shall record every request the programmable handler receives — method, path, headers and body. |
| FR-HL-04 | The system shall provide a log capture `ILoggerProvider` that records every log line with its arguments, scopes and exception. |
| FR-HL-05 | The system shall provide a fixed clock whose `now` is set by the test and can be moved by a given duration. |

---

## 4. Data Model

### 4.0 Identifier Strategy

The kit stores nothing and addresses nothing persistently. The only identifiers it handles are the
**sentinel values** it generates per check — customer, subscription and checkout ids, references, keys
and secrets — and the **catalog codes** (`kit-plan`, `kit-product`, `kit-coupon`), which the fixture maps
to its provider's own ids. Sentinels are unique per check, so a leaked value identifies the check that
leaked it.

### 4.1 Entity Relationship Diagram

```mermaid
erDiagram
    CONFORMANCE_SUITE ||--|| PROVIDER_FIXTURE : "is generic over"
    PROVIDER_FIXTURE ||--|| PROVIDER_STUB : exposes
    PROVIDER_FIXTURE ||--|| WEBHOOK_SIGNER : exposes
    PROVIDER_FIXTURE ||--|| CAPABILITY_DECLARATION : exposes
    PROVIDER_STUB ||--o{ STUB_ANSWER : "is programmed with"
    PROVIDER_STUB ||--o{ STUB_CALL : records
    CONFORMANCE_SUITE ||--|| CONFORMANCE_CATALOG : uses
```

### 4.2 Capability Declaration Fields

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| Styles | set of `CheckoutStyles` | at least one | The checkout styles the provider supports. |
| CanCancelCheckout | bool | required | Whether an open checkout can be canceled at the provider. |
| SubscriptionStatuses | map raw status → `SubscriptionStates` | each raw status once; `Unknown` not a target | Every subscription status the provider documents. |
| CheckoutStatuses | map raw status → `CheckoutStates` | each raw status once | Every checkout status the provider documents. |
| WebhookTolerance | duration | greater than zero | How far a webhook timestamp may be from `now`, either way. |

### 4.3 Stub Answer Fields

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| Kind | Ok · ClientError · ServerError · Timeout · NetworkFailure · NotWhatWasAsked · Status | required | What the stub does on the next matching call. |
| ErrorCode | string | required for ClientError | The provider error code to return. |
| RawStatus | string | required for Status | The provider status to report. |
| ExpiresAt | date-time | optional | The expiry the stub reports for a checkout. |
| CancelsAt | date-time | optional | A scheduled cancellation the stub reports for a subscription. |

### 4.4 Stub Call Fields

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| Operation | `IBillingProvider` operation | required | Which operation the call served. |
| Reference | string | optional | The reference the provider sent, when the call carried one. |
| Proof | string | optional | The reference proof the provider sent, when the call carried one. |

### 4.5 Conformance Catalog Fields

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| PlanCode | string | `kit-plan` | A plan with a monthly and a yearly cycle. |
| ProductCode | string | `kit-product` | A one-off product. |
| CouponCode | string | `kit-coupon` | A coupon. |

---

## 5. Public API Surface

The names below are the kit's public .NET API; the namespace is `ArturRios.Billing.Testing`.

### 5.1 Conformance Suites

| Member | Description | Requirement |
| --- | --- | --- |
| `BillingResultConformance<TFixture>` | Checks of §3.2 for every operation. | FR-PL-01, FR-RS-01 – FR-RS-07 |
| `CheckoutConformance<TFixture>` | Checks of §3.3. | FR-PL-01, FR-CK-01 – FR-CK-13 |
| `SubscriptionConformance<TFixture>` | Checks of §3.4. | FR-PL-01, FR-SU-01 – FR-SU-09 |
| `PortalAndPriceConformance<TFixture>` | Checks of §3.5. | FR-PL-01, FR-PP-01 – FR-PP-03 |
| `WebhookConformance<TFixture>` | Checks of §3.6. | FR-PL-01, FR-WH-01 – FR-WH-10 |
| `ReferenceProofConformance<TFixture>` | Checks of §3.7. | FR-PL-01, FR-RF-01 – FR-RF-06 |
| `SettingsConformance<TFixture>` | Checks of §3.8. | FR-PL-01, FR-ST-01 – FR-ST-05 |
| `BillingOffConformance` | Concrete checks of §3.10 against `NullBillingProvider`. | FR-NB-01 – FR-NB-03 |
| `ConformanceSuite<TFixture>` | Base of every generic suite: builds the provider under test, installs the log capture, enforces §3.9 after each check. | FR-LG-01 – FR-LG-03, FR-PL-13 |

### 5.2 Extension Points

| Member | Description | Requirement |
| --- | --- | --- |
| `IBillingProviderFixture` | `Register(services, read, prefix, proofOptions)`; `Settings(prefix, catalog)`; `WebhookSecret`; `Stub`; `Signer`; `Capabilities`. Has a parameterless constructor. | FR-PL-02, FR-PL-08 |
| `IBillingProviderStub` | `Answer(operation, StubAnswer)`; `Calls`; builders for neutral subscription, purchase and malformed event bodies. | FR-PL-03 |
| `IWebhookSigner` | `Sign(body, at)` returning the signature headers; `SignatureHeaderName`. | FR-PL-04 |
| `ProviderCapabilities` | The capability declaration record, with `Validate()`. | FR-PL-05, FR-PL-06 |
| `StubAnswer`, `StubCall`, `ProviderOperations` | The neutral programming vocabulary. | FR-PL-03 |
| `ConformanceCatalog` | The catalog codes. | FR-PL-08 |

### 5.3 Helpers

| Member | Description | Requirement |
| --- | --- | --- |
| `ProgrammableHttpHandler` | Queued answers by method and path; timeout and network failure; request recording. | FR-HL-01 – FR-HL-03 |
| `LogCapture` | Capturing `ILoggerProvider`. | FR-HL-04 |
| `FixedClock` | A settable, movable `now`. | FR-HL-05 |
| `Sentinels` | Generates the per-check sentinel values. | FR-LG-02 |

---

## 6. Non-Functional Requirements

| ID | Category | Requirement |
| --- | --- | --- |
| NFR-01 | Isolation | The system shall build a fresh provider under test, stub and log capture for every check, sharing no state between checks. |
| NFR-02 | Determinism | The system shall take every time it uses from the fixed clock, never from the system clock. |
| NFR-03 | Security | The system shall use no real credential and contact no network host. |
| NFR-04 | Maintainability | The system shall expose every public type with XML documentation. |
| NFR-05 | Compatibility | The system shall target the platform defined in the [Technology Stack Document](Technology%20Stack%20Document.md). |
| NFR-06 | Diagnosability | The system shall state, in each failing check's message, the expected and the actual outcome. |

No performance thresholds are defined: the suites run against in-memory stubs, and the owner set none.

---

## 7. Authorization Matrix

The kit is a test library with a single kind of actor — the test project using it — and no access
control. This section is therefore omitted.

---

## 8. Check Lifecycle Strategy

The kit holds no state between checks. Each check follows the same lifecycle:

```mermaid
flowchart TD
    A[Check starts] --> B[Create fixture, fixed clock,<br/>sentinels and log capture]
    B --> C{Capability declaration valid?}
    C -->|No| X[Fail, naming the fault]
    C -->|Yes| D[Register provider under kit prefix<br/>with the fixture's settings]
    D --> E[Program the stub with stub answers]
    E --> F[Call the provider operation]
    F --> G[Assert the outcome against the contract rule]
    G --> H{Any log line carries a sentinel or a body?}
    H -->|Yes| Y[Fail, naming the logging rule]
    H -->|No| I[Pass]
```

Nothing survives the check: the fixture, stub, service provider and log capture are disposed with it.

---

## 9. Traceability

| Feature | Requirements |
| --- | --- |
| F-01 Provider plug-in | FR-PL-01 through FR-PL-13 |
| F-02 Result conformance | FR-RS-01 through FR-RS-07 |
| F-03 Checkout conformance | FR-CK-01 through FR-CK-13 |
| F-04 Subscription conformance | FR-SU-01 through FR-SU-09 |
| F-05 Portal and price conformance | FR-PP-01 through FR-PP-03 |
| F-06 Webhook conformance | FR-WH-01 through FR-WH-10 |
| F-07 Reference proof conformance | FR-RF-01 through FR-RF-06 |
| F-08 Settings conformance | FR-ST-01 through FR-ST-05 |
| F-09 Logging hygiene | FR-LG-01 through FR-LG-03 |
| F-10 Billing-off conformance | FR-NB-01 through FR-NB-03 |
| F-11 Test helpers | FR-HL-01 through FR-HL-05 |

| Business Rule | Realized by |
| --- | --- |
| BR-01 | FR-PL-11 |
| BR-02 | FR-PL-12 |
| BR-03 | FR-PL-03 |
| BR-04 | FR-HL-01, FR-HL-02, FR-HL-03 |
| BR-05 | FR-PL-05, FR-PL-07 |
| BR-06 | FR-PL-05, FR-PL-06 |
| BR-07 | FR-RS-01 through FR-RS-07 |
| BR-08 | FR-SU-01, FR-SU-02, FR-SU-03, FR-SU-04 |
| BR-09 | FR-CK-08, FR-CK-09 |
| BR-10 | FR-CK-10, FR-CK-11, FR-CK-12, FR-CK-13 |
| BR-11 | FR-WH-01 through FR-WH-06, FR-WH-09 |
| BR-12 | FR-WH-07, FR-WH-08 |
| BR-13 | FR-RF-01 through FR-RF-06 |
| BR-14 | FR-SU-05 |
| BR-15 | FR-ST-01 through FR-ST-04 |
| BR-16 | FR-LG-01, FR-LG-02, FR-LG-03 |
| BR-17 | FR-NB-01, FR-NB-02, FR-NB-03 |
| BR-18 | FR-PL-09 |
| BR-19 | FR-PL-10 |
| BR-20 | FR-PL-13 |
| BR-21 | FR-CK-01, FR-CK-02, FR-CK-03 |
| BR-22 | FR-CK-04, FR-CK-05, FR-CK-06 |

Area codes: PL provider plug-in · RS billing results · CK checkouts · SU subscription operations ·
PP portal and prices · WH webhook reading · RF reference proof · ST settings and registration ·
LG logging hygiene · NB billing off · HL test helpers.
