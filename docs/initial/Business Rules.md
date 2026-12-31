# Business Rules — ArturRios.Billing.Testing

The kit turns `ArturRios.Billing`'s business rules (its `docs/initial/Business Rules.md`) into tests.
These are the rules of the kit itself: how a provider plugs in, and what each check expects.

## Domain Entities

| Entity | What it represents |
|---|---|
| **Conformance suite** | The kit's abstract test classes, which a provider's test project derives from. |
| **Provider fixture** | What a provider supplies to build its provider under test: its registration, under a settings prefix and settings the kit gives. |
| **Provider stub** | The provider's stubbed API, behind an interface the kit defines. The kit programs it in neutral terms; the provider turns each instruction into its API's own answer. |
| **Stub answer** | One neutral instruction to the stub: answer Ok with a value, a 4xx with an error code, a 5xx, a timeout, a network failure, an answer that is not what was asked, or a given raw status. |
| **Webhook signer** | What a provider supplies to sign a sample webhook body, at a given time, the way its provider does. |
| **Capability declaration** | What a provider declares about the things the contract lets providers differ on: the checkout styles it supports, whether it can cancel a checkout, the subscription and checkout statuses it documents with their neutral states, and its webhook timestamp tolerance. |
| **Programmable HTTP handler** | A shipped `HttpMessageHandler` a provider can build its stub on, recording every request it receives. |
| **Log capture** | A shipped logger that records every log line, so the kit can check none carries an id or a secret. |
| **Fixed clock** | A shipped `now`, so webhook timestamps are tested at exact distances from it. |
| **Gateway fixture** | What a gateway package supplies to build its gateway under test: its registration, settings, notification secret, stub, signer and gateway capability declaration. |
| **Gateway stub** | The company's stubbed API, behind `IPaymentGatewayStub`, programmed in neutral gateway terms: succeeded, declined, needs the customer, not found, server error, timeout, network failure, undocumented, and the issuing country of a card. |
| **Gateway capability declaration** | What a gateway package declares: company, currencies, method interfaces, whether it passes idempotency keys, its notification tolerance, its notification kinds and their neutral types, and one kind it does not map. |
| **Fake gateway** | `FakePaymentGateway`, an in-memory gateway a billing engine's tests use instead of a company. |

## Relationships

| From | To | Cardinality |
|---|---|---|
| Provider test project | Conformance suite | derives from it, once per configuration it runs |
| Provider | Provider fixture, stub, signer, declaration | exactly one of each per configuration |
| Provider stub | Programmable HTTP handler | zero or one: a provider may keep its own stub |
| Conformance suite | Kit version | the kit's version, independent of the core's |

## Rules

| ID | Rule | Rationale |
|---|---|---|
| BR-01 | The kit references `ArturRios.Billing` and never a provider package; a provider references the kit from its test project only. | The kit is neutral, and never ships inside an app. |
| BR-02 | The kit's versions move on their own; each release states the `ArturRios.Billing` version it references. | The owner's decision: the kit is versioned independently. |
| BR-03 | Each provider keeps its own stub, behind the kit's stub interface; the kit programs it only in neutral terms. | Only the provider knows its API's wire format; Paddle keeps its existing `PaddleStub`. |
| BR-04 | The kit ships a programmable `HttpMessageHandler` a provider may build its stub on. | Polar and Stripe need not each write the plumbing. |
| BR-05 | A provider declares its capabilities explicitly, and the kit checks the provider against its declaration; the kit never infers a capability from stub answers. | Inferring would let a broken operation pass as an unsupported one. |
| BR-06 | The declaration lists only what the contract lets providers differ on: the checkout styles it supports, whether a checkout can be canceled, the documented subscription statuses and their neutral states, the documented checkout statuses and their neutral states, and the webhook timestamp tolerance. | Everything else the contract fixes, so the kit fixes it too. |
| BR-07 | A 4xx-class stub answer must give Rejected with the error code, except when a subscription's cancellation state is read, where it must give Unavailable; a 5xx-class answer, a timeout, a network failure, or an answer that is not what was asked must give Unavailable; no call may throw. | The core's BR-01 to BR-03, and its BR-13 for the read of a subscription. |
| BR-08 | Every declared subscription status must map to its declared neutral state and keep its raw status; a status outside the declaration must map to Unknown, and asking whether such a subscription is canceled must give Unavailable. | The core's BR-11 to BR-13. |
| BR-09 | Every declared checkout status must map to its declared neutral state; a status outside the declaration must give Unavailable. | The core's BR-15. |
| BR-10 | A provider declared able to cancel must answer Canceled for an open checkout; one declared unable must answer NotCancelable with the expiry. Either must answer AlreadyExpired for an expired checkout and AlreadyPaid for a paid one. | The core's BR-14, and Polar's checkout that cannot be canceled. |
| BR-11 | A webhook must read Invalid for a wrong signature, a missing signature header, or a timestamp just beyond the declared tolerance on either side of `now`; and must read as authentic just within it. | The core's BR-08; the tolerance is tested at its edges. |
| BR-12 | An authentic webhook with a malformed payload must read Unreadable; webhook header names must match in any case. | The core's BR-09 and BR-10. |
| BR-13 | An event must carry the reference only when its proof verifies; a missing, malformed or wrong proof must carry none. | The core's BR-05 to BR-07. |
| BR-14 | A provider id the plan map does not hold must be reported with no plan code. | The core's BR-21. |
| BR-15 | Settings must be read under the prefix the kit gives; a missing setting must fail registration naming the setting and never its value; registering must make no call to the stub. | The core's BR-23 and BR-24. |
| BR-16 | No log line written during any kit test may contain a customer id, subscription id, checkout id, reference, key, secret or body the kit used. | The core's prohibition on logging ids and secrets. |
| BR-17 | `NullBillingProvider` must answer every call Unavailable and read every webhook as Invalid. | The core's BR-25. |
| BR-18 | A provider may run the suite more than once, with different settings, and must pass each run. | Stripe runs it under both merchant models. |
| BR-19 | Every kit test names the contract rule it checks, so a failure says which rule the provider broke. | A conformance failure must be actionable. |
| BR-20 | The kit runs against stubs only and never calls a real provider. | Tests must be fast, repeatable and free of live keys. |
| BR-21 | A checkout in a declared style must return what that style needs; a checkout in a style the provider does not declare must be Rejected with the library's error code. | The core's BR-19; Paddle supports the embedded style only. |
| BR-22 | A coupon code outside the coupon map, a reference over 200 characters, or a quantity below one must be Rejected with the library's error code, before any call to the stub. | The core's BR-04, BR-17, BR-18 and BR-29. |
| BR-23 | The kit also references `ArturRios.Billing.Gateway`, and never a gateway package. | The kit stays neutral for gateways as for providers (BR-01). |
| BR-24 | A gateway package plugs in as a provider does: its own fixture, its own stub programmed only in neutral gateway terms, a signer, and an explicit capability declaration the kit checks it against. | The rules of BR-03 to BR-06, for gateways. |
| BR-25 | A declined stub answer must give Declined with its code; a customer step must give NeedsCustomer with a customer action; a server error, timeout, network failure or undocumented answer must give Unavailable; no call may throw. | The core's BR-30 to BR-33. |
| BR-26 | A gateway request the library refuses — wrong amount for its mode, currency outside the declaration, missing or over-long idempotency key, missing token or reference, Pix outside BRL — must be Declined with the library's code, before any call to the stub. | The core's BR-34, BR-36 and BR-38. |
| BR-27 | A card issued in Brazil, confirmed or charged in a currency other than BRL, must be Declined with `billing.card_currency_mismatch` with no charge reaching the stub; in BRL it must go through. | The core's BR-37. |
| BR-28 | A gateway declared to pass idempotency keys must send each request's key to the company unchanged. | The core's BR-34. |
| BR-29 | A notification must be Accepted only when its signature verifies within the declared tolerance, with its declared neutral type and the company's event id; Refused otherwise, or when its verified body cannot be parsed; Ignored when of a kind the package does not map. | The core's BR-39 and BR-40. |
| BR-30 | A gateway must implement exactly the method interfaces it declares. | The core's BR-41. |
| BR-31 | No log line written during a gateway check may contain a token, key, secret, reference, body or card detail the kit used. | The core's BR-35 and its logging prohibition. |
| BR-32 | The kit ships `FakePaymentGateway`, an in-memory gateway with a configurable company and currencies, scripted outcomes, recorded calls and signed notifications, which passes the kit's own gateway suites; several run side by side. | Moneta's tests need a company that is not a company, and two of them to test fallback (Moneta's BR-11). |
| BR-33 | A price must carry an amount in every currency the provider declares, at least one, and never two in the same currency. | The core's BR-42. |
| BR-34 | A gateway package's factory must create, from the fixture's credentials, a gateway of its own company that behaves as the registered one, and must refuse a missing or malformed credential field with `billing.credentials_invalid`, naming the field and never its value, before any call to the stub; the fake gateway has a factory too. | The core's BR-45: Moneta creates one gateway per seller account. |
| BR-35 | A gateway must answer Unavailable with `OutcomeUnknown` true when a call that moves money or saves a card times out or meets a server error after the stub received it, must read a card confirmation back by its id, and must find a payment by its reference. | The core's BR-32, BR-33 and BR-34: an engine never charges twice after a timeout, and learns a card saved after a customer step. |
| BR-36 | The fake gateway can be scripted to have acted behind an unknown outcome, and to leave a confirmation waiting for the customer until the test completes it. | Moneta's tests must reach the double-charge and 3-D Secure paths with no company. |
| BR-37 | A provider must refuse a missing or over-long idempotency key, and a malformed customer email, with the library's code before any call; must pass each key unchanged when it declares that its provider takes keys; must pass a checkout's customer email; and must cancel a subscription at once or at the end of its period, as asked. | The core's BR-47, BR-48 and BR-49. |

## Validation Constraints

| Field | Constraints |
|---|---|
| Capability declaration | Required; every documented status listed once, with exactly one neutral state; tolerance greater than zero. |
| Provider fixture | Must register the provider from the settings and prefix the kit gives. |
| Webhook signer | Must sign at the time the kit gives, not the system clock. |

## Permissions

Not applicable: the kit is a test library with no users or roles.

## Lifecycle

Not applicable: the kit holds no state between tests. Each test builds its provider and stub afresh.

## Prohibitions

- Never reference a provider package from the kit.
- Never call a real provider, or use a live key.
- Never infer a provider's capabilities from its answers.
- Never let a kit test pass on a provider that breaks the rule it names.
