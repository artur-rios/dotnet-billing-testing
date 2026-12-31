# System Requirements Document — ArturRios.Billing.Testing

## 1. Introduction

### 1.1 Purpose

This document specifies the functional and non-functional requirements for
**ArturRios.Billing.Testing**, the conformance test kit of the `ArturRios.Billing` family.

The concrete technology stack — platform and language versions, libraries and tooling — is defined in
the [Technology Stack Document](Technology%20Stack%20Document.md). This document states requirements
and refers to that one for specific technologies and versions rather than restating them.

Throughout, **"the system"** is the kit. Since 2026-12-12 it also holds the payment-gateway contract
(`ArturRios.Billing.Gateway`, `IPaymentGateway`) to the same standard: §3.12 to §3.15 cover gateway
packages, and the in-memory fake gateway billing engines test against. A requirement phrased "the system shall check that the
provider …" means the kit contains a conformance test that passes when the provider under test behaves
that way and fails, naming the contract rule, when it does not. Rule ids written `core BR-xx` are the
business rules of `ArturRios.Billing` (its `docs/initial/Business Rules.md`); plain `BR-xx` ids are the
kit's own ([Business Rules](../initial/Business%20Rules.md)).

### 1.2 Scope

The kit covers fifteen areas: the provider plug-in points, billing results, checkouts, subscription
operations, the portal and prices, webhook reading, the reference proof, settings and registration,
logging hygiene, billing off, the shipped test helpers, and — for gateways — the gateway plug-in
points, gateway operation checks, gateway notification checks, and the fake gateway.

### 1.3 Definitions

| Term | Definition |
| --- | --- |
| **Check** | One conformance test in a suite. |
| **Library refusal** | A `Rejected` result carrying one of `ArturRios.Billing`'s own `billing.` error codes (`BillingErrorCodes`), produced before any call to the provider's API. |
| **Stub call** | One request the provider under test made to its stub, as the stub records it. |
| **Configuration** | One fixture with its settings; a provider may run the suites under several. |
| **Kit prefix** | The settings prefix the kit chooses for a test and hands to the fixture. |
| **Gateway under test** | The `IPaymentGateway` a gateway fixture registers. |
| **Gateway refusal** | A Declined gateway result carrying one of `ArturRios.Billing.Gateway`'s `billing.` codes (`GatewayErrorCodes`), produced before any call to the company. |
| **Fake gateway** | `FakePaymentGateway`: an in-memory gateway a billing engine's tests use instead of a company. |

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
| FR-PL-03 | The system shall define a stub interface that the kit programs only with neutral stub answers and that reports the stub calls it received, each with its operation, the idempotency key the provider would have seen, the customer email a checkout passed, and the cancellation timing a subscription cancellation asked for. |
| FR-PL-04 | The system shall define a webhook signer interface that returns the signature headers for a given body at a given time. |
| FR-PL-05 | The system shall define a capability declaration holding the supported checkout styles, whether a checkout can be canceled, the documented subscription statuses with their neutral states, the documented checkout statuses with their neutral states, the webhook timestamp tolerance, the currencies its prices are sold in, and whether its provider takes idempotency keys. |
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
| FR-RS-02 | The system shall check that every provider operation but `GetSubscriptionStateAsync` answers `Rejected`, carrying the stub's error code, when the stub answers a client error with that code, and that `GetSubscriptionStateAsync` answers `Unavailable`: a subscription that cannot be read is never reported as refused or canceled (core BR-13). |
| FR-RS-03 | The system shall check that every provider operation answers `Unavailable` when the stub answers a server error. |
| FR-RS-04 | The system shall check that every provider operation answers `Unavailable` when the stub times out. |
| FR-RS-05 | The system shall check that every provider operation answers `Unavailable` when the stub fails at the network. |
| FR-RS-06 | The system shall check that every provider operation answers `Unavailable` when the stub's answer is not what was asked. |
| FR-RS-07 | The system shall check that no provider operation throws for any stub answer. |
| FR-RS-08 | The system shall check that every creating or changing operation (`CreateCheckoutAsync`, `CancelCheckoutAsync`, `ChangePlanAsync`, `ChangeQuantityAsync`, `CancelSubscriptionAsync`) answers `Rejected` with `billing.idempotency_key_missing` for an empty key and `billing.idempotency_key_too_long` for one of 256 characters, with no stub call. |
| FR-RS-09 | The system shall check, for a provider declared to take idempotency keys, that each creating or changing operation sends its key to the stub unchanged. |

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
| FR-CK-14 | The system shall check that a checkout whose customer email is malformed is `Rejected` with `billing.email_invalid`, with no stub call. |
| FR-CK-15 | The system shall check that a checkout with a customer email and no customer id passes that email to the stub. |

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
| FR-SU-10 | The system shall check that `CancelSubscriptionAsync` asks the stub for a cancellation at once when called Immediately, and at the end of the period when called AtPeriodEnd, answering `Ok` when the stub accepts either. |

### 3.5 Portal and Prices (PP)

| ID | Requirement |
| --- | --- |
| FR-PP-01 | The system shall check that `CreatePortalSessionAsync` answers `Ok` with an absolute URI when the stub accepts. |
| FR-PP-02 | The system shall check that `GetPricesAsync` returns one price for each cycle of the catalog plan and one for the catalog product, under the catalog's codes, each with an amount in every currency the capability declaration lists. |
| FR-PP-03 | The system shall check that every price carries at least one `PriceAmount`, no currency twice, each a whole amount of minor units with a three-letter ISO 4217 currency code, and that the one-off product's price has no cycle. |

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

### 3.12 Gateway Plug-in (GP)

| ID | Requirement |
| --- | --- |
| FR-GP-01 | The system shall provide two abstract conformance suites for gateway packages, `PaymentGatewayConformance<TFixture>` (§3.13) and `GatewayNotificationConformance<TFixture>` (§3.14), generic over the gateway's fixture type, for a gateway package's test project to derive from. |
| FR-GP-02 | The system shall define `IPaymentGatewayFixture`, through which the gateway package registers its gateway under test into a service collection from a settings reader and the kit prefix, and supplies its settings, the credentials its factory takes, its notification secret, stub, signer and capability declaration; it has a parameterless constructor. |
| FR-GP-03 | The system shall define `IPaymentGatewayStub`, which the kit programs only with neutral `GatewayStubAnswer`s per `GatewayOperations` value, and which reports every `GatewayStubCall` it received: the operation, the idempotency key the company would have seen, and whether money would have moved. |
| FR-GP-04 | The system shall define `GatewayStubAnswer` with exactly the cases Succeeded (with the payment Pending or Succeeded), Declined (with a company code), NeedsCustomer, NotFound, ServerError, Timeout, NetworkFailure and Undocumented, and a way to set the issuing country of the card an entry token or method token names. |
| FR-GP-05 | The system shall define `GatewayOperations` with exactly the values CheckCredentials, PrepareCardEntry, ConfirmCard, GetCardConfirmation, ChargeSavedMethod, StartPixPayment, Refund, GetPayment, FindPayment, GetSavedMethod, RemoveSavedMethod and ReadNotification. |
| FR-GP-06 | The system shall define `GatewayCapabilities` holding the company name, the currencies, the method interfaces implemented (card, Pix, Pix Automático), whether the package passes idempotency keys to the company, the notification tolerance, the company's notification kinds with their neutral `GatewayEventTypes`, one notification kind the package does not map, whether the package verifies a notification by reading its object back, and whether it prepares card entry without calling the company. |
| FR-GP-07 | The system shall fail a gateway suite, naming the fault, when its declaration lists no currency, no method interface, a notification kind twice, or a tolerance that is not greater than zero. |
| FR-GP-08 | The system shall read every gateway expectation from the capability declaration and never from the stub's answers. |
| FR-GP-09 | The system shall route every request the gateway under test makes through the fixture's stub, so no check reaches a real company. |
| FR-GP-10 | The system shall name, in every gateway check's display name or failure message, the `ArturRios.Billing` business rule (core BR-30 to BR-46) it enforces. |
| FR-GP-11 | The system shall reference `ArturRios.Billing.Gateway` and no gateway package, and state in each release's CHANGELOG entry the `ArturRios.Billing.Gateway` version it references. |
| FR-GP-12 | The system shall let a gateway fixture sign notifications through the existing `IWebhookSigner`. |

### 3.13 Gateway Operation Checks (GK)

| ID | Requirement |
| --- | --- |
| FR-GK-01 | The system shall check that every gateway operation answers Succeeded with its value when the stub answers Succeeded. |
| FR-GK-02 | The system shall check that every gateway operation answers Declined, carrying the stub's code, when the stub declines; card entry is left out for a gateway declared to prepare it without calling the company (FR-GK-20). |
| FR-GK-03 | The system shall check that `ConfirmCardAsync` and `ChargeSavedMethodAsync` answer NeedsCustomer, with a non-empty customer action, when the stub asks for a customer step: `ChargeSavedMethodAsync` with the payment in the NeedsCustomer state, and `ConfirmCardAsync`, in each mode, with a pending confirmation carrying a non-empty `ConfirmationId`, the payment in the NeedsCustomer state in Pay and PayAndSave, and no saved method. |
| FR-GK-04 | The system shall check that every gateway operation answers Unavailable when the stub answers a server error, times out, fails at the network, or gives an undocumented answer; card entry is left out for a gateway declared to prepare it without calling the company (FR-GK-20). |
| FR-GK-05 | The system shall check that no gateway operation throws for any stub answer. |
| FR-GK-06 | The system shall check that `ConfirmCardAsync` answers a non-empty `ConfirmationId` in every mode, and a payment only in Pay mode, a payment and a saved method in PayAndSave mode, and a saved method only in Save mode, the method carrying a token, a customer token, a brand, four last digits, an expiry and the issuing country. |
| FR-GK-07 | The system shall check, for a gateway whose currencies include one other than BRL, that confirming or charging a card issued in Brazil in that currency answers Declined with `billing.card_currency_mismatch` with no charge reaching the stub, and that the same card in BRL goes through. |
| FR-GK-08 | The system shall check that a request with a wrong amount for its mode, a currency outside the declaration, a missing or over-long idempotency key, a missing token, a missing or over-long reference, or a Pix amount outside BRL answers Declined with the matching `billing.` code, with no call reaching the stub. |
| FR-GK-09 | The system shall check that a gateway declared to pass idempotency keys sends each request's key unchanged to the stub. |
| FR-GK-10 | The system shall check that `RemoveSavedMethodAsync` answers Succeeded with true when the stub removes the method, and with false when the stub answers NotFound. |
| FR-GK-11 | The system shall check that `CheckCredentialsAsync` answers Succeeded with true when the stub accepts the credentials, and Declined when it refuses them. |
| FR-GK-12 | The system shall check, for a gateway implementing `IPixGateway`, that `StartPixPaymentAsync` answers a `PixCharge` with a non-empty payload and the expiry the stub gave. |
| FR-GK-13 | The system shall check that the gateway under test implements exactly the method interfaces its declaration lists. |
| FR-GK-14 | The system shall check that the gateway's settings are read under the kit prefix, that a missing setting fails registration naming the setting and never its value, and that registering makes no call to the stub. |
| FR-GK-15 | The system shall check that no log line written during a gateway check contains a token, key, secret, reference, body or card detail the kit used. |
| FR-GK-16 | The system shall check that the package's `IPaymentGatewayFactory` names the declared company, creates from the fixture's credentials a gateway that answers the stub like the registered one, and answers Declined with `billing.credentials_invalid` — naming the field, never its value, with no call to the stub — for each credential field left out or emptied. |
| FR-GK-17 | The system shall check that `ConfirmCardAsync`, `ChargeSavedMethodAsync`, `RefundAsync` and `StartPixPaymentAsync` answer Unavailable with `OutcomeUnknown` true when the stub times out or answers a server error after receiving the request. |
| FR-GK-18 | The system shall check that `GetCardConfirmationAsync`, given the `ConfirmationId` of a pending confirmation, answers the complete confirmation for its mode once the stub completes the customer step, NeedsCustomer while it is open, and Declined with the stub's code when it fails or the stub does not know the id. |
| FR-GK-19 | The system shall check that `FindPaymentAsync` answers the payment the stub holds under a reference the kit set, and Succeeded with null for a reference the stub does not hold. |
| FR-GK-20 | For a gateway declared to prepare card entry without calling the company, the system shall check that `PrepareCardEntryAsync` answers Succeeded with a card entry for the declared company, with no call to the stub, whatever the stub is programmed to answer. |
| FR-GK-21 | The system shall check that `GetSavedMethodAsync` answers Succeeded with the method whose token it was given, its issuing country set, when the stub holds the method, and Declined when the stub answers NotFound. |

### 3.14 Gateway Notification Checks (GW)

| ID | Requirement |
| --- | --- |
| FR-GW-01 | The system shall check that a signed notification of each declared kind is Accepted with its declared neutral type, the company's event id, the object's id and the reference the kit set. |
| FR-GW-02 | The system shall check that a notification with a wrong signature, no signature header, or a signing time just beyond the declared tolerance on either side of `now` is Refused, and that one just within it is Accepted. |
| FR-GW-03 | The system shall check that a verified notification whose body cannot be parsed is Refused. |
| FR-GW-04 | The system shall check that a verified notification of the declared unmapped kind is Ignored. |
| FR-GW-05 | The system shall check that notification header names match in any case. |
| FR-GW-06 | The system shall check that the same notification read twice gives the same event id. |
| FR-GW-07 | The system shall check that reading a notification never throws and never calls the stub, except for a gateway declared to verify by reading the object back. |
| FR-GW-08 | The system shall check that a notification of a declared dispute kind is Accepted naming the disputed payment, with the dispute's id in `DisputeId` and, for DisputeClosed, how it ended in `DisputeOutcome`, sent once Won and once Lost (core FR-GN-09), and one of a declared card-saving kind is Accepted with MethodSaved or MethodSaveFailed naming the confirmation's id (core BR-46). |

### 3.15 Fake Gateway (FG)

| ID | Requirement |
| --- | --- |
| FR-FG-01 | The system shall provide `FakePaymentGateway`, implementing `IPaymentGateway`, `ICardGateway` and `IPixGateway`, in memory, with no network call. |
| FR-FG-02 | `FakePaymentGateway` shall take its company name and currencies in its constructor, defaulting to `fake` and to BRL and USD. |
| FR-FG-03 | `FakePaymentGateway.Script<T>(GatewayOperations operation, GatewayResult<T> result)` shall queue the result the next call of that operation answers; an operation with nothing queued shall answer Succeeded with generated ids, its payments and refunds Succeeded. |
| FR-FG-04 | `FakePaymentGateway.Calls` shall list every call in order, with its operation, its request and its idempotency key. |
| FR-FG-05 | `FakePaymentGateway` shall check every request with `GatewayRequestValidator` before answering, as a gateway package does. |
| FR-FG-06 | `FakePaymentGateway.SetIssuerCountry(token, country)` shall make the card an entry or method token names issued in that country, so core BR-37 applies to it. |
| FR-FG-07 | A second call with an idempotency key already used for the same operation shall answer the first call's result and record no new money movement. |
| FR-FG-08 | `FakePaymentGateway.Notify(type, objectId, reference, at, disputeOutcome)` shall return a `GatewayNotification` signed with the fake's own secret, which its `ReadNotificationAsync` verifies within 300 seconds of `now`; the dispute's outcome is required for DisputeClosed and refused for any other type (`ArgumentException`). |
| FR-FG-09 | Two `FakePaymentGateway` instances shall share no state, so a billing engine can test fallback between two companies. |
| FR-FG-10 | The kit's own tests shall run both gateway suites against `FakePaymentGateway`, which passes them. |
| FR-FG-11 | The system shall provide `FakePaymentGatewayFactory`, an `IPaymentGatewayFactory` for a given company whose `Create` returns the same `FakePaymentGateway` for the same credentials, so a test scripts the gateway the engine creates; its one credential field is `account`. |
| FR-FG-12 | `FakePaymentGateway` shall answer `FindPaymentAsync` from the payments it holds by reference, and `GetCardConfirmationAsync` from its confirmations; a confirmation scripted NeedsCustomer stays pending until the test calls `CompleteCustomerStep(confirmationId, succeeded)`. |
| FR-FG-13 | `FakePaymentGateway.ScriptActedButUnknown(operation)` shall make the next call of a money-moving operation record its payment or refund, as the company would, and answer Unavailable with `OutcomeUnknown` true, so an engine's test can check it never charges twice. |
| FR-FG-14 | `FakePaymentGateway` shall answer `GetSavedMethodAsync` from the methods it holds, Declined with its not-found code for any other token, and `HoldSavedMethod(method)` shall hold a method under its token, replacing the one held there and setting its issuing country, so a test stands in for a company-side card update before it notifies MethodUpdated. |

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
| Reference | string | optional | The reference the provider sent, when the call carried one: on a `CreateCheckout` call, as the request carries it under the reference field of the `ReferenceProofOptions` the fixture was registered with. |
| Proof | string | optional | The reference proof the provider sent, when the call carried one: on a `CreateCheckout` call, as the request carries it under the proof field of those options, unverified. |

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
| `BillingResultConformance<TFixture>` | Checks of §3.2 for every operation. | FR-PL-01, FR-RS-01 – FR-RS-09 |
| `CheckoutConformance<TFixture>` | Checks of §3.3. | FR-PL-01, FR-CK-01 – FR-CK-15 |
| `SubscriptionConformance<TFixture>` | Checks of §3.4. | FR-PL-01, FR-SU-01 – FR-SU-10 |
| `PortalAndPriceConformance<TFixture>` | Checks of §3.5. | FR-PL-01, FR-PP-01 – FR-PP-03 |
| `PaymentGatewayConformance<TFixture>` | Checks of §3.13 for a gateway package. | FR-GP-01, FR-GK-01 – FR-GK-21 |
| `GatewayNotificationConformance<TFixture>` | Checks of §3.14 for a gateway package. | FR-GP-01, FR-GW-01 – FR-GW-07 |
| `WebhookConformance<TFixture>` | Checks of §3.6. | FR-PL-01, FR-WH-01 – FR-WH-10 |
| `ReferenceProofConformance<TFixture>` | Checks of §3.7. | FR-PL-01, FR-RF-01 – FR-RF-06 |
| `SettingsConformance<TFixture>` | Checks of §3.8. | FR-PL-01, FR-ST-01 – FR-ST-05 |
| `BillingOffConformance` | Concrete checks of §3.10 against `NullBillingProvider`. | FR-NB-01 – FR-NB-03 |
| `ConformanceSuite<TFixture>` | Base of every generic suite: builds the provider under test, installs the log capture, enforces §3.9 after each check. | FR-LG-01 – FR-LG-03, FR-PL-13 |

### 5.2 Extension Points

| Member | Description | Requirement |
| --- | --- | --- |
| `IBillingProviderFixture` | `Register(services, read, prefix, proofOptions)`, whose proof options the fixture also tells its stub, which reads a checkout's reference and proof, and writes an event's, under their field names (FR-RF-06); `Settings(prefix, catalog)`; `RequiredSettings(prefix)`, the full names of the settings among them that the provider cannot be registered without, at least one, which the kit cannot tell from the optional ones (FR-ST-02); `WebhookSecret`; `Stub`; `Signer`; `SignerWithAnotherSecret`, which signs as `Signer` does with a secret of the provider's form that is not `WebhookSecret` (FR-WH-02); `Capabilities`. Has a parameterless constructor. | FR-PL-02, FR-PL-08 |
| `IBillingProviderStub` | `Answer(operation, StubAnswer)`; `Calls`; builders for neutral subscription, purchase and malformed event bodies: `SubscriptionEventBody(StubSubscriptionEvent)`, `PurchaseEventBody(StubPurchaseEvent)` and `MalformedEventBody()`. | FR-PL-03 |
| `IWebhookSigner` | `Sign(body, at)` returning the signature headers; `SignatureHeaderName`. | FR-PL-04 |
| `ProviderCapabilities` | The capability declaration record, with `Validate()`. | FR-PL-05, FR-PL-06 |
| `StubAnswer`, `StubCall`, `ProviderOperations`, `StubSubscriptionEvent`, `StubPurchaseEvent` | The neutral programming vocabulary. Each event description has the `Reference` and the `Proof` the event carries back from its checkout, either of them or none. | FR-PL-03 |
| `ConformanceCatalog` | The catalog codes. | FR-PL-08 |
| `IPaymentGatewayFixture` | `Register(services, read, prefix)`; `Settings(prefix)`; `Credentials`; `NotificationSecret`; `Stub`; `Signer`; `Capabilities`. Has a parameterless constructor. | FR-GP-02 |
| `IPaymentGatewayStub` | `Answer(GatewayOperations, GatewayStubAnswer)`; `SetIssuerCountry(token, country)`; `Calls`; builders for a notification body of a given kind. | FR-GP-03, FR-GP-04 |
| `GatewayStubAnswer`, `GatewayStubCall`, `GatewayOperations` | The neutral gateway programming vocabulary. | FR-GP-03 – FR-GP-05 |
| `GatewayCapabilities` | The gateway capability declaration, with `Validate()`. | FR-GP-06, FR-GP-07 |
| `FakePaymentGateway` | `Script<T>`, `ScriptActedButUnknown`, `CompleteCustomerStep`, `Calls`, `SetIssuerCountry`, `HoldSavedMethod`, `Notify`, plus every member of `IPaymentGateway`, `ICardGateway` and `IPixGateway`. | FR-FG-01 – FR-FG-10, FR-FG-12 – FR-FG-14 |
| `FakePaymentGatewayFactory` | `IPaymentGatewayFactory` over fakes, one per credentials set. | FR-FG-11 |

### 5.3 Helpers

| Member | Description | Requirement |
| --- | --- | --- |
| `ProgrammableHttpHandler` | Queued answers by method and path; timeout and network failure; request recording. | FR-HL-01 – FR-HL-03 |
| `LogCapture` | Capturing `ILoggerProvider`. | FR-HL-04 |
| `FixedClock` | A settable, movable `now`. | FR-HL-05 |
| `Sentinels`, `Sentinel`, `SentinelKinds` | Generates the per-check sentinel values, each of a kind: a customer, subscription or checkout id, a reference, a key or a secret. `CheckContext.Sentinels` holds a check's. | FR-LG-02 |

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
| F-02 Result conformance | FR-RS-01 through FR-RS-09 |
| F-03 Checkout conformance | FR-CK-01 through FR-CK-15 |
| F-04 Subscription conformance | FR-SU-01 through FR-SU-10 |
| F-05 Portal and price conformance | FR-PP-01 through FR-PP-03 |
| F-06 Webhook conformance | FR-WH-01 through FR-WH-10 |
| F-07 Reference proof conformance | FR-RF-01 through FR-RF-06 |
| F-08 Settings conformance | FR-ST-01 through FR-ST-05 |
| F-09 Logging hygiene | FR-LG-01 through FR-LG-03 |
| F-10 Billing-off conformance | FR-NB-01 through FR-NB-03 |
| F-11 Test helpers | FR-HL-01 through FR-HL-05 |
| F-12 Gateway plug-in | FR-GP-01 through FR-GP-12 |
| F-13 Gateway operation conformance | FR-GK-01 through FR-GK-21 |
| F-14 Gateway notification conformance | FR-GW-01 through FR-GW-08 |
| F-15 Fake gateway | FR-FG-01 through FR-FG-13 |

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
| BR-23 | FR-GP-11 |
| BR-24 | FR-GP-02 through FR-GP-09, FR-GP-12, FR-GK-20 |
| BR-25 | FR-GK-01 through FR-GK-05 |
| BR-26 | FR-GK-08 |
| BR-27 | FR-GK-07 |
| BR-28 | FR-GK-09 |
| BR-29 | FR-GW-01 through FR-GW-07 |
| BR-30 | FR-GK-13 |
| BR-31 | FR-GK-15 |
| BR-32 | FR-FG-01 through FR-FG-10 |
| BR-33 | FR-PL-05, FR-PP-02, FR-PP-03 |
| BR-34 | FR-GK-16, FR-FG-11 |
| BR-35 | FR-GK-03, FR-GK-17, FR-GK-18, FR-GK-19, FR-GW-08 |
| BR-36 | FR-FG-12, FR-FG-13 |
| BR-37 | FR-RS-08, FR-RS-09, FR-CK-14, FR-CK-15, FR-SU-10 |

Area codes: PL provider plug-in · RS billing results · CK checkouts · SU subscription operations ·
PP portal and prices · WH webhook reading · RF reference proof · ST settings and registration ·
LG logging hygiene · NB billing off · HL test helpers · GP gateway plug-in · GK gateway operation
checks · GW gateway notification checks · FG fake gateway.
