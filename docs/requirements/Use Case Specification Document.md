# Use Case Specification Document — ArturRios.Billing.Testing

## 1. Introduction

### 1.1 Purpose

This document specifies the use cases for **ArturRios.Billing.Testing**. Each use case describes actor
interactions, preconditions, postconditions, main flows, and alternative/exception flows.

The kit is a test library, so its use cases are what a provider's test project, or the kit's own test
project, does with it. "Passes" and "fails" mean the xUnit outcome of the checks involved. Requirement
ids are those of the [System Requirements Document](System%20Requirements%20Document.md).

### 1.2 Actors

| Actor | Description |
| --- | --- |
| **Provider author** | Writes a provider package's fixture, stub, signer and capability declaration, and derives the suites. |
| **Provider test project** | The xUnit test project of a provider package, run by `dotnet test` locally and in CI. Holds every capability of the kit. |
| **Provider under test** | The `IBillingProvider` the fixture registers; the system under test of every check. |
| **Provider stub** | The provider's stubbed API, programmed by the kit; an external system from the kit's point of view. |
| **Kit's own test project** | The kit repository's tests, which run the suites against `NullBillingProvider`, a fake provider and rule-breaking fakes. |

### 1.3 Use Case Overview

```mermaid
graph LR
    subgraph Actors
        A1(("Provider author"))
        A2(("Provider test project"))
        A3(("Kit's own test project"))
    end

    subgraph "Plug-in"
        UC01[UC-01: Plug a provider into the kit]
    end

    subgraph "Contract checks"
        UC02[UC-02: Check billing results]
        UC03[UC-03: Check checkouts]
        UC04[UC-04: Check subscription operations]
        UC05[UC-05: Check the portal and prices]
        UC06[UC-06: Check webhook reading]
        UC07[UC-07: Check the reference proof]
        UC08[UC-08: Check settings and registration]
        UC09[UC-09: Check logging hygiene]
        UC10[UC-10: Check billing off]
    end

    subgraph "Helpers"
        UC11[UC-11: Provide the test helpers]
    end

    A1 --> UC01
    A2 --> UC02
    A2 --> UC03
    A2 --> UC04
    A2 --> UC05
    A2 --> UC06
    A2 --> UC07
    A2 --> UC08
    A2 --> UC09
    A3 --> UC10
    A1 --> UC11
    A3 --> UC02
```

---

## 2. Use Case Specifications

---

### UC-01: Plug a provider into the kit

| Field | Value |
| --- | --- |
| **ID** | UC-01 |
| **Name** | Plug a provider into the kit |
| **Actors** | Provider author, Provider test project |
| **Description** | The provider author implements the kit's extension points and derives the suites, so the provider's test project runs every conformance check against the provider. |
| **Preconditions** | The provider's test project references the kit and the provider package; the provider has a stub of its API. |
| **Postconditions** | The provider test project lists every check of every derived suite, each named with the rule it enforces, and running them touches only the stub. |
| **Requirements** | FR-PL-01, FR-PL-02, FR-PL-03, FR-PL-04, FR-PL-05, FR-PL-06, FR-PL-07, FR-PL-08, FR-PL-09, FR-PL-10, FR-PL-11, FR-PL-12, FR-PL-13 |

**Main Flow**

1. The provider author implements `IBillingProviderFixture`: registration under the kit prefix, the
   settings that map the conformance catalog to the provider's ids, the webhook secret, the stub, the
   signer and the capability declaration.
2. The author puts the provider's stub behind `IBillingProviderStub` and its signing behind
   `IWebhookSigner`.
3. The author derives each generic suite once with the fixture type.
4. The provider test project runs; the kit validates the capability declaration.
5. The kit builds the provider under test through the fixture for each check, routing its requests to
   the stub.
6. The test project reports each check under a name that carries the contract rule it enforces.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The capability declaration lists a status twice, declares no style, or declares a tolerance not greater than zero. | Every check of the suite fails with a message naming the fault. |
| AF-02 | The provider runs under more than one configuration (Stripe's two merchant models). | The author writes one fixture per configuration and derives each suite once per fixture; each derivation runs and reports independently. |
| AF-03 | The fixture's settings do not map a catalog code. | The checks that need the code fail, naming the missing catalog code. |
| AF-04 | The provider makes a request that bypasses the stub. | The check fails, naming the stubs-only rule. |

---

### UC-02: Check billing results

| Field | Value |
| --- | --- |
| **ID** | UC-02 |
| **Name** | Check billing results |
| **Actors** | Provider test project, Kit's own test project, Provider under test, Provider stub |
| **Description** | The kit checks that every provider operation answers `Ok`, `Rejected` or `Unavailable` exactly as the contract says, and never throws. |
| **Preconditions** | UC-01 is done; the suite `BillingResultConformance<TFixture>` is derived. |
| **Postconditions** | Each operation has been exercised under every kind of stub answer, and the provider's outcomes are recorded as passes or as failures naming core BR-01 to BR-03. |
| **Requirements** | FR-RS-01, FR-RS-02, FR-RS-03, FR-RS-04, FR-RS-05, FR-RS-06, FR-RS-07 |

**Main Flow**

1. For each provider operation, the kit programs the stub to answer Ok and calls the operation.
2. The kit asserts the result is `Ok` with a value.
3. The kit repeats with a client error carrying a sentinel error code and asserts `Rejected` with that
   code.
4. The kit repeats with a server error, a timeout, a network failure and an answer that is not what was
   asked, and asserts `Unavailable` for each.
5. Throughout, the kit asserts that no call threw.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | An operation throws for any stub answer. | The check fails, naming core BR-01 and the operation. |
| AF-02 | A client error yields `Rejected` without the error code, or with another code. | The check fails, naming core BR-02. |
| AF-03 | A server error, timeout, network failure or unexpected answer yields anything but `Unavailable`. | The check fails, naming core BR-03. |

---

### UC-03: Check checkouts

| Field | Value |
| --- | --- |
| **ID** | UC-03 |
| **Name** | Check checkouts |
| **Actors** | Provider test project, Provider under test, Provider stub |
| **Description** | The kit checks checkout creation in each declared style, the library's own refusals before any call, checkout state mapping, and checkout cancellation against the declaration. |
| **Preconditions** | UC-01 is done; the suite `CheckoutConformance<TFixture>` is derived. |
| **Postconditions** | Checkout creation, reading and cancellation are checked against core BR-04, BR-14, BR-15, BR-17 to BR-20 and BR-29. |
| **Requirements** | FR-CK-01, FR-CK-02, FR-CK-03, FR-CK-04, FR-CK-05, FR-CK-06, FR-CK-07, FR-CK-08, FR-CK-09, FR-CK-10, FR-CK-11, FR-CK-12, FR-CK-13 |

**Main Flow**

1. For each declared style, the kit starts a subscription checkout for the catalog plan and asserts the
   session carries what the style needs: a `Url` for hosted; a `Url` or `ClientSecret` for embedded.
2. For each declared checkout status, the kit programs the stub to report it, reads the checkout's
   state, and asserts the declared neutral state and the raw status.
3. The kit programs the stub with an open checkout and cancels it; it asserts `Canceled` when the
   provider declares it can cancel, or `NotCancelable` with the stub's expiry when it declares it
   cannot.
4. The kit cancels an expired checkout and asserts `AlreadyExpired`, then a paid one and asserts
   `AlreadyPaid`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A style the provider does not declare is requested. | The kit asserts `Rejected` with `billing.style_not_supported` and no stub call. |
| AF-02 | The coupon code is not in the coupon map. | The kit asserts `Rejected` with `billing.unknown_coupon` and no stub call. |
| AF-03 | The reference is longer than 200 characters. | The kit asserts `Rejected` with `billing.reference_too_long` and no stub call. |
| AF-04 | The quantity is below one. | The kit asserts `Rejected` with `billing.quantity_invalid` and no stub call. |
| AF-05 | The plan or product code is not in the plan map. | The kit asserts `Rejected` with `billing.unknown_plan` or `billing.unknown_product` and no stub call. |
| AF-06 | The stub reports a checkout status outside the declaration. | The kit asserts `Unavailable`. |
| AF-07 | The provider answers any of the above otherwise. | The check fails, naming the core rule it enforces. |

---

### UC-04: Check subscription operations

| Field | Value |
| --- | --- |
| **ID** | UC-04 |
| **Name** | Check subscription operations |
| **Actors** | Provider test project, Provider under test, Provider stub |
| **Description** | The kit checks subscription state mapping, the plan map, scheduled cancellation, the library's refusals for plan and quantity changes, cancellation, and reading whether a subscription is canceled. |
| **Preconditions** | UC-01 is done; the suite `SubscriptionConformance<TFixture>` is derived. |
| **Postconditions** | Subscription behaviour is checked against core BR-11 to BR-13, BR-17, BR-20, BR-21 and BR-29. |
| **Requirements** | FR-SU-01, FR-SU-02, FR-SU-03, FR-SU-04, FR-SU-05, FR-SU-06, FR-SU-07, FR-SU-08, FR-SU-09 |

**Main Flow**

1. For each declared subscription status, the kit builds a subscription event through the stub, signs
   it with the signer at the fixed clock's `now`, reads it, and asserts the declared neutral state and
   the raw status.
2. The kit builds an event scheduled to cancel at a given time and asserts `CancelsAtPeriodEnd` and
   `CancelsAt`.
3. For each declared status, the kit programs the stub and asks `GetSubscriptionStateAsync`; it asserts
   `Canceled` for a status declared `Canceled`, and `NotCanceled` otherwise.
4. The kit cancels a subscription the stub accepts to cancel and asserts `Ok`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | An event carries a status outside the declaration. | The kit asserts `Unknown` and the raw status. |
| AF-02 | `GetSubscriptionStateAsync` meets a status outside the declaration. | The kit asserts `Unavailable`. |
| AF-03 | An event names a provider id not in the plan map. | The kit asserts no plan code. |
| AF-04 | A plan change names a plan code not in the plan map. | The kit asserts `Rejected` with `billing.unknown_plan` and no stub call. |
| AF-05 | A quantity change asks for a quantity below one. | The kit asserts `Rejected` with `billing.quantity_invalid` and no stub call. |
| AF-06 | The provider answers any of the above otherwise. | The check fails, naming the core rule it enforces. |

---

### UC-05: Check the portal and prices

| Field | Value |
| --- | --- |
| **ID** | UC-05 |
| **Name** | Check the portal and prices |
| **Actors** | Provider test project, Provider under test, Provider stub |
| **Description** | The kit checks that a portal session is an absolute URI and that prices come back in the contract's shape, under the catalog's codes. |
| **Preconditions** | UC-01 is done; the suite `PortalAndPriceConformance<TFixture>` is derived. |
| **Postconditions** | Portal and prices are checked against core BR-22. |
| **Requirements** | FR-PP-01, FR-PP-02, FR-PP-03 |

**Main Flow**

1. The kit programs the stub to accept a portal session and calls `CreatePortalSessionAsync` with a
   sentinel customer id; it asserts `Ok` with an absolute URI.
2. The kit programs the stub with prices for every catalog entry and calls `GetPricesAsync`.
3. The kit asserts one price per catalog plan cycle and one for the catalog product, each in minor
   units with a three-letter currency code, the product's with no cycle.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The portal answer is not an absolute URI. | The check fails, naming the portal requirement. |
| AF-02 | A catalog entry has no price, a price has a fractional or negative amount, or a currency is not three letters. | The check fails, naming core BR-22. |

---

### UC-06: Check webhook reading

| Field | Value |
| --- | --- |
| **ID** | UC-06 |
| **Name** | Check webhook reading |
| **Actors** | Provider test project, Provider under test |
| **Description** | The kit checks that the provider authenticates webhooks against the caller's `now` and the declared tolerance, reads malformed payloads as unreadable, matches header names in any case, and never throws. |
| **Preconditions** | UC-01 is done; the suite `WebhookConformance<TFixture>` is derived. |
| **Postconditions** | Webhook reading is checked against core BR-08 to BR-10. |
| **Requirements** | FR-WH-01, FR-WH-02, FR-WH-03, FR-WH-04, FR-WH-05, FR-WH-06, FR-WH-07, FR-WH-08, FR-WH-09, FR-WH-10 |

**Main Flow**

1. The kit builds a subscription event body through the stub and signs it with the signer at the fixed
   clock's `now`.
2. The kit reads it with that `now` and asserts an event.
3. The kit signs bodies exactly the declared tolerance before and after `now` and asserts events.
4. The kit sets the fixed clock far from the system clock, signs and reads there, and asserts an event.
5. The kit reads the same webhook with its header names in lower, upper and mixed case and asserts the
   same reading each time.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The body is signed with another secret. | The kit asserts `Invalid`. |
| AF-02 | The signature header is missing. | The kit asserts `Invalid`. |
| AF-03 | The body is signed one second beyond the tolerance, before or after `now`. | The kit asserts `Invalid`. |
| AF-04 | The authentic body is malformed. | The kit asserts `Unreadable`. |
| AF-05 | Reading throws for any body or headers. | The check fails, naming core BR-01. |

---

### UC-07: Check the reference proof

| Field | Value |
| --- | --- |
| **ID** | UC-07 |
| **Name** | Check the reference proof |
| **Actors** | Provider test project, Provider under test, Provider stub |
| **Description** | The kit checks that a checkout sends its reference with a proof that verifies, and that an event reports a reference only when its proof verifies, under default and custom proof options. |
| **Preconditions** | UC-01 is done; the suite `ReferenceProofConformance<TFixture>` is derived. |
| **Postconditions** | The reference proof is checked against core BR-05 to BR-07. |
| **Requirements** | FR-RF-01, FR-RF-02, FR-RF-03, FR-RF-04, FR-RF-05, FR-RF-06 |

**Main Flow**

1. The kit starts a checkout with a sentinel reference and reads the reference and proof the stub
   recorded.
2. The kit asserts `ReferenceProof.Verifies` accepts them under the fixture's webhook secret.
3. The kit builds a subscription event carrying the reference and a valid proof, signs and reads it, and
   asserts the event reports the reference.
4. The kit registers the provider with non-default `ReferenceProofOptions` and repeats steps 1–3.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The event carries the reference without a proof. | The kit asserts no reference. |
| AF-02 | The event carries a malformed proof. | The kit asserts no reference. |
| AF-03 | The event carries a proof of another reference, or one made under another secret. | The kit asserts no reference. |
| AF-04 | The provider ignores the custom proof options. | The check fails, naming core BR-07. |

---

### UC-08: Check settings and registration

| Field | Value |
| --- | --- |
| **ID** | UC-08 |
| **Name** | Check settings and registration |
| **Actors** | Provider test project, Provider under test, Provider stub |
| **Description** | The kit checks that the provider reads its settings under the kit prefix, fails registration naming a missing setting and never a value, makes no call at registration, and has a usable name. |
| **Preconditions** | UC-01 is done; the suite `SettingsConformance<TFixture>` is derived. |
| **Postconditions** | Registration is checked against core BR-23, BR-24 and BR-26. |
| **Requirements** | FR-ST-01, FR-ST-02, FR-ST-03, FR-ST-04, FR-ST-05 |

**Main Flow**

1. The kit picks a fresh kit prefix and registers the provider with the fixture's settings under it.
2. The kit asserts registration succeeded and the stub recorded no call.
3. The kit asserts the provider's `Name` is a non-empty lowercase path segment.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The settings are offered without the kit prefix. | The kit asserts registration fails. |
| AF-02 | One required setting is removed, for each in turn. | The kit asserts registration fails and the message names that setting. |
| AF-03 | Any failure message contains a setting's value. | The check fails, naming core BR-24. |

---

### UC-09: Check logging hygiene

| Field | Value |
| --- | --- |
| **ID** | UC-09 |
| **Name** | Check logging hygiene |
| **Actors** | Provider test project, Provider under test |
| **Description** | In every check of every generic suite, the kit captures the provider's logs and fails the check when a log line carries a sentinel value or a body. |
| **Preconditions** | UC-01 is done; any generic suite is derived. |
| **Postconditions** | No check passes while the provider logs an id, reference, key, secret or body. |
| **Requirements** | FR-LG-01, FR-LG-02, FR-LG-03 |

**Main Flow**

1. Before each check, the kit generates sentinel values and installs the log capture into the provider
   under test's logging.
2. The check runs with the sentinels as every id, reference, key and secret.
3. After the check, the kit searches every captured line — message, arguments, scopes, exception — for
   any sentinel and any body the check used.
4. Finding none, the check's own outcome stands.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A captured line contains a sentinel or a body. | The check fails, naming the logging prohibition and the kind of value leaked, without printing the value. |

---

### UC-10: Check billing off

| Field | Value |
| --- | --- |
| **ID** | UC-10 |
| **Name** | Check billing off |
| **Actors** | Kit's own test project |
| **Description** | The kit checks that `NullBillingProvider` answers every operation `Unavailable` and reads every webhook as `Invalid`, through a concrete suite that needs no fixture. |
| **Preconditions** | The kit references `ArturRios.Billing`. |
| **Postconditions** | Billing off is checked against core BR-25. |
| **Requirements** | FR-NB-01, FR-NB-02, FR-NB-03 |

**Main Flow**

1. The kit's own test project runs `BillingOffConformance`.
2. The suite calls every operation of `NullBillingProvider` and asserts `Unavailable`.
3. The suite reads a webhook with any headers and body and asserts `Invalid`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | Any operation answers other than `Unavailable`, or a webhook reads other than `Invalid`. | The check fails, naming core BR-25. |

---

### UC-11: Provide the test helpers

| Field | Value |
| --- | --- |
| **ID** | UC-11 |
| **Name** | Provide the test helpers |
| **Actors** | Provider author, Kit's own test project |
| **Description** | The kit ships a programmable HTTP handler, a log capture and a fixed clock, usable by the suites and by any provider's own tests. |
| **Preconditions** | None. |
| **Postconditions** | A provider can build its stub on the programmable handler, capture logs, and fix `now`, without writing that plumbing. |
| **Requirements** | FR-HL-01, FR-HL-02, FR-HL-03, FR-HL-04, FR-HL-05 |

**Main Flow**

1. The provider author queues answers on `ProgrammableHttpHandler` by method and path and plugs it into
   the provider's `HttpClient`.
2. The provider makes requests; the handler answers each from its queue and records it.
3. The author installs `LogCapture` and reads the captured lines.
4. The author sets `FixedClock` to a time and moves it by a duration.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A request matches no queued answer. | The handler answers a server error and records the unmatched request, so the provider sees an unexpected failure rather than a hang. |
| AF-02 | A timeout is queued. | The handler raises the same exception `HttpClient` raises on timeout. |
| AF-03 | A network failure is queued. | The handler raises the same exception `HttpClient` raises on a connection failure. |

---

## 3. Use Case — Requirements Traceability

| Use Case | Requirements |
| --- | --- |
| UC-01: Plug a provider into the kit | FR-PL-01 through FR-PL-13 |
| UC-02: Check billing results | FR-RS-01 through FR-RS-07 |
| UC-03: Check checkouts | FR-CK-01 through FR-CK-13 |
| UC-04: Check subscription operations | FR-SU-01 through FR-SU-09 |
| UC-05: Check the portal and prices | FR-PP-01, FR-PP-02, FR-PP-03 |
| UC-06: Check webhook reading | FR-WH-01 through FR-WH-10 |
| UC-07: Check the reference proof | FR-RF-01 through FR-RF-06 |
| UC-08: Check settings and registration | FR-ST-01 through FR-ST-05 |
| UC-09: Check logging hygiene | FR-LG-01, FR-LG-02, FR-LG-03 |
| UC-10: Check billing off | FR-NB-01, FR-NB-02, FR-NB-03 |
| UC-11: Provide the test helpers | FR-HL-01 through FR-HL-05 |

---

## 4. State Diagrams

### 4.1 Check Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Arranged : fixture, clock, sentinels, log capture created
    Arranged --> Invalid : capability declaration fails validation
    Arranged --> Registered : provider registered under kit prefix
    Registered --> Acted : stub programmed, operation called
    Acted --> Failed : outcome breaks the contract rule
    Acted --> Audited : outcome matches the contract rule
    Audited --> Failed : a log line carries a sentinel or a body
    Audited --> Passed : no leak found
    Invalid --> [*]
    Failed --> [*]
    Passed --> [*]
```
