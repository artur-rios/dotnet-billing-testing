# Changelog

All notable changes to `ArturRios.Billing.Testing` are recorded in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.5.0] - 2026-12-31

References `ArturRios.Billing` 0.3.0 and `ArturRios.Billing.Gateway` 0.3.0.

### Added

- `BillingResultConformance<TFixture>`, the first provider suite (UC-02, FR-RS-01 to FR-RS-09). A provider's test
  project derives it once per fixture and inherits ten checks: every operation answers Ok with its value when the stub
  answers Ok; Rejected with the stub's code to a client error, except `GetSubscriptionStateAsync`, which answers
  Unavailable (core BR-13); Unavailable to a server error, a timeout, a network failure and an answer that is not
  what was asked, one check each; nothing throws; an empty or 256-character idempotency key is Rejected with its
  `billing.` code before any stub call; and a provider declared to take keys sends each one unchanged. A failure names
  the rule and the operation: core BR-01, BR-02, BR-03, BR-13 or BR-47.
- A package that derives it needs a stub that answers every `ProviderOperations` value, for whatever checkout,
  subscription or customer id the kit passes (the kit makes its own ids for each check), and that turns
  `StubAnswer.ClientError` into a refusal its package reads as Rejected, not a 429. `IBillingProviderStub.Answer` and
  `StubAnswer.ClientError` now say so. Nothing changes for a package that does not derive the suite.
- `CheckoutConformance<TFixture>`, the checkout suite (UC-03, FR-CK-01 to FR-CK-15). A provider's test project
  derives it once per fixture and inherits fifteen checks, each read from the capability declaration: a checkout in
  a declared hosted style answers a session with a `Url`, and in a declared embedded style one with a `Url` or a
  `ClientSecret`; an undeclared style, a coupon code or a plan or product code that is not in its map, a reference
  of 201 characters, a quantity of zero and a malformed customer email are each Rejected with the library's
  `billing.` code before any stub call; a well-formed customer email with no customer id reaches the stub; every
  declared checkout status read through `GetCheckoutStateAsync` answers its declared state and the raw status, and
  an undeclared one Unavailable; canceling an open checkout answers Canceled for a provider declared able to cancel
  and NotCancelable with the stub's expiry for one declared unable; and canceling an expired or a paid checkout
  answers AlreadyExpired or AlreadyPaid. A failure names the rule and the operation: core BR-04, BR-14, BR-15,
  BR-17 to BR-20, BR-29 or BR-48, and BR-01 when a call throws. A check the declaration makes moot (a style it does
  not list, the other answer to `CanCancelCheckout`, no declared status with the Open, Expired or Paid state) passes
  without calling the provider.
- A package that derives it needs no new member on its stub or fixture. Its stub answers `StubAnswer.Ok` for
  `CreateCheckout` in the style the request asks for and records the email in `StubCall.CustomerEmail`; reports a
  `StubAnswer.Status` queued for `GetCheckoutState` or `CancelCheckout` exactly as given, with its expiry, as what
  the checkout of that call is, a status its provider does not document included; and, for a cancel, answers every
  request its package makes to cancel that checkout and lets an open one be canceled where the provider can.
  `IBillingProviderStub.Answer`, `StubAnswer.Status` and `StubCall.CustomerEmail` now say so.
- `SubscriptionConformance<TFixture>`, the subscription suite (UC-04, FR-SU-01 to FR-SU-10). A provider's test
  project derives it once per fixture and inherits ten checks, each read from the capability declaration: every
  declared subscription status, read from a signed subscription event, maps to its declared state and keeps the raw
  status, and an undeclared one is Unknown with its raw status; a subscription whose provider id is not in the plan
  map is reported with no plan code; one scheduled to cancel is reported with `CancelsAtPeriodEnd` and the time in
  `CancelsAt`; `GetSubscriptionStateAsync` answers Canceled only for a declared status whose state is Canceled,
  NotCanceled for every other declared status and Unavailable for an undeclared one; `ChangePlanAsync` to a plan
  code that is not in the plan map and `ChangeQuantityAsync` to a quantity of zero are Rejected with the library's
  `billing.` code before any stub call; `CancelSubscriptionAsync` answers Ok when the stub accepts; and a
  cancellation asked Immediately, then AtPeriodEnd, reaches the stub with that timing each time. A failure names
  the rule and the operation, or `ReadWebhook` for an event: core BR-11 to BR-13, BR-17, BR-20, BR-21, BR-29 or
  BR-49, and BR-01 when a call or the reading of an event throws.
- `StubSubscriptionEvent`, the neutral description of an event about a subscription: its event id, subscription
  id, raw status and time, the catalog plan and cycle it is to (none for a provider id the plan map does not hold)
  and, when it is scheduled to cancel, when.
- `PortalAndPriceConformance<TFixture>`, the portal and price suite (UC-05, FR-PP-01 to FR-PP-03). A provider's
  test project derives it once per fixture and inherits three checks: `CreatePortalSessionAsync` answers Ok with an
  absolute URI when the stub accepts the session; `GetPricesAsync` returns one price for each cycle of the catalog
  plan and one for the catalog product, under the catalog's codes, each with an amount in every currency the
  capability declaration lists; and every price it returns carries at least one amount and no currency twice, each
  amount zero or more minor units with a three-letter currency code, the one-off product's price with no cycle. A
  failure names the rule and the operation: the kit's FR-PP-01 for the portal, core BR-22 or BR-42 for a price, and
  BR-01 when a call throws. The declared currencies are compared whatever their case; a declaration that lists none
  leaves no currency to look for; and an amount in a currency the declaration does not list, or a price under a code
  the catalog does not have, is not a fault. `ArturRios.Billing`'s `Price` and `PriceAmount` already refuse a
  negative amount, a currency code that is not three letters, a price with no amount and one with two amounts in
  the same currency, so a package meets those as the library's `ArgumentException`; the suite reads each price for
  them all the same.
- A package that derives it needs no new member on its stub or fixture. Its stub answers `StubAnswer.Ok` for
  `CreatePortalSession` with the portal's address, for whatever customer id the kit passes, and for `GetPrices`
  with a price for each cycle of the catalog plan and for the catalog product, under the provider ids its
  fixture's settings map them to, each with an amount in every currency its declaration's `Currencies` lists.
  `IBillingProviderStub.Answer` now says so.
- `WebhookConformance<TFixture>`, the webhook suite (UC-06, FR-WH-01 to FR-WH-10). A provider's test project
  derives it once per fixture and inherits ten checks of `ReadWebhook`: a subscription event and a purchase event
  the fixture's signer signed at the check's clock each read as an event; a webhook signed with another secret
  reads Invalid; so does a signed one sent without its signature header, its other headers kept, and one sent with
  no header at all; one signed a second more than the declared tolerance before `now` reads Invalid, and so does
  one signed a second more than it after `now`, a check each; one signed exactly the declared tolerance before
  `now`, and one exactly after, read as events; the stub's malformed body, signed, reads Unreadable; a signed
  webhook reads as the same event with its header names in lower, upper and mixed case as with the names the signer
  wrote; a webhook signed and read with the check's clock set years before, then years after, the system clock
  reads as an event, so the time checked is the one the caller passes; and reading never throws, and always answers
  Invalid, Unreadable or an event, for the stub's three bodies and five of the kit's own that are no event (an
  empty one included), each signed, signed with another secret, sent with no header and sent with headers that
  hold no signature. A failure names the rule and `ReadWebhook`: core BR-08 for the signature, the tolerance and
  the caller's time, BR-09 for the header names, BR-10 for the malformed body and for a reading that is none of the
  three, and BR-01 when a reading throws. The headers reach the provider in a dictionary that matches names
  exactly, as a host may pass them, so the package finds its headers under any case itself. What an event says
  about its subscription or its purchase is not this suite's to check.
- `StubPurchaseEvent`, the neutral description of an event about a one-off purchase: its event id, purchase id and
  time, and the catalog product that was bought.
- `ReferenceProofConformance<TFixture>`, the reference proof suite (UC-07, FR-RF-01 to FR-RF-06). A provider's test
  project derives it once per fixture and inherits eight checks. A subscription checkout and a one-off purchase
  checkout, in every declared style, each reach the stub with the request's reference and a proof
  `ReferenceProof.Verifies` accepts under the fixture's webhook secret. A signed subscription event and a signed
  purchase event each report the reference they carry with its valid proof, and none when they carry it with no
  proof; with a malformed one (an empty proof, the valid proof cut one character short, the valid proof with one
  character more, one of the right length that is not hexadecimal, and the valid proof in upper case); with the
  valid proof of another reference; or with a proof made under another secret, a check each. And, registered with
  reference proof options of the kit's own (the label `artur-rios/billing-testing/reference-proof/v1`, the fields
  `kit_ref` and `kit_ref_proof`), the provider sends a checkout's reference and proof in those fields, the proof
  made under that label, and reports an event's reference when its proof was made under that label and none when it
  was made under the library's default one, a check for signing and one for verifying. A failure names the rule and
  the operation, `CreateCheckout` or `ReadWebhook`: core BR-05 for a checkout's proof, BR-06 for an event's
  reference, BR-07 for the options, BR-01 when a call or a reading throws, and the kit's FR-PL-08 when the
  fixture's settings do not map the catalog plan or the catalog product. It never quotes a reference or a proof.
  The kit makes and checks every proof with `ArturRios.Billing`'s `ReferenceProof` and computes none itself.
- `StubSubscriptionEvent.Reference` and `Proof`, and `StubPurchaseEvent.Reference` and `Proof`: the reference and the
  proof an event carries back from its checkout, either of them or none.
- Logging hygiene, in every check of every provider suite (UC-09, FR-LG-01 to FR-LG-03). It is no suite to derive:
  `ConformanceSuite<TFixture>` holds each check to it once the check's own body has passed, and a check whose body
  failed keeps its own failure. The check fails, naming the kit's BR-16 (the contract's prohibition on logging ids
  and secrets), when a line the provider under test logged carries a customer, subscription or checkout id, a
  reference or an idempotency key the kit gave it, the over-long reference and key of the refusal checks included;
  the fixture's `WebhookSecret`; the value of a setting of the fixture's whose name says it holds a key, a secret, a
  token or a password; or a webhook body the kit sent. A line is read whole: its message, its arguments (a list or a
  set of named values is read value by value), its scopes and its exception, with its inner exceptions and the data
  it carries. A value is found wherever it is written, inside an address too, so a line that logs the real URL of a
  call fails where one that logs its path template passes. The failure names the line's level and logger, the
  operation the kit was calling when the line was written (or says the provider was being registered), the kind of
  value and the part of the line that carries it, and never shows the value. A secret of the fixture's, or a body,
  shorter than eight characters is not looked for (the bodies `null` and `{}` are in lines that leak nothing), and
  neither is what the contract lets a provider log: an operation, an error code, a status, a plan, product or coupon
  code, an event's id and type.
- `Sentinels`, with `Sentinel` and `SentinelKinds`: the helper that makes a check's sentinel values, each
  `kit_{kind}_{tag}_{number}` and listed in `Made` with its kind (a customer, subscription or checkout id, a
  reference, a key or a secret). `CheckContext.Sentinels` holds the ones of the running check; a provider's own
  tests can make theirs with `new Sentinels()`.
- A package that derives a suite needs no new member on its stub or fixture for the logging check. Its fixture's
  `WebhookSecret`, and the keys and secrets of its `Settings`, are sentinels of eight characters or more, as
  `IBillingProviderFixture` now says; and its provider logs through the `ILogger` the kit's services give it, where
  the kit's `LogCapture` is installed (a package that makes its requests through `IHttpClientFactory` removes the
  factory's default loggers, which write each request's address).
- `SettingsConformance<TFixture>`, the settings suite (UC-08, FR-ST-01 to FR-ST-05). A provider's test project
  derives it once per fixture and inherits five checks of how its package is registered. The package asks for every
  setting by a name under the kit prefix, and does not register from the same settings offered under their names
  without the prefix; with any one of the settings its fixture names as required left out, registration fails with
  a message that names the setting in full, prefix included; no registration failure shows the value of a setting
  (the failure of the registration without the prefix, of one with each setting left out, and of one with each
  setting given a value of the kit's own, which a package that checks the setting's form refuses); registering the
  provider, building its services and resolving it makes no call to the stub; and the provider's `Name` is a
  non-empty lowercase identifier a URL path segment takes unescaped: the letters `a` to `z`, digits, `-`, `.`, `_`
  and `~`, and neither `.` nor `..`. A registration fails when the fixture's `Register`, the building of the
  services or the resolving of the `IBillingProvider` throws, whatever the exception, so a package may check its
  settings when it is registered or when its provider is built; the message read is the exception's, with its inner
  exceptions'. A failure names the rule and the registration it was made from: core BR-23 for the prefix, BR-24 for
  a missing setting and for a value shown, BR-26 for the name, and the kit's FR-ST-04 for a call. A value looked for
  in a failure is one of eight characters or more, and a failure of the suite never quotes one: where it repeats a
  package's message, each value is replaced by the name of its setting.
- The logging check covers every registration the settings suite makes: a line the provider logs while it is
  registered, or refused, fails the check under the kit's BR-16 when it carries a key or a secret of the settings
  it was offered, the value the kit gave a setting whose name says it holds a key, a secret, a token or a password
  included, and the failure names the registration the line was written during.
- A package that derives the settings suite needs its fixture to give every setting under the kit prefix, to let
  whatever its package's registration throws come through `Register`, and to be registered more than once in a
  check, each time on a fixture of its own. The suite never expects a setting the fixture does not name as required
  to fail a registration, and nothing of a setting's form: a package that takes any value passes.
- `BillingOffConformance`, the billing-off suite (UC-10, FR-NB-01 to FR-NB-03). It is concrete and needs no
  fixture: a test project derives it with an empty class (`public sealed class BillingOff : BillingOffConformance;`)
  and inherits two checks of `ArturRios.Billing`'s `NullBillingProvider`. Each check registers billing off afresh
  with the library's own `AddNullBilling()`, from no setting, and resolves the `IBillingProvider` an app would be
  given. Every operation answers Unavailable, called with ids, keys and a reference made for the check and a
  subscription checkout for the catalog plan; and every webhook reads Invalid: with no header and with a signature
  header of the kit's own, each with an empty body, an event's body and a body that is no document. A failure names
  core BR-25 and the operation, or `ReadWebhook`, a call that throws included, and core BR-25 too when billing off
  cannot be registered or registers no provider. The checks are held to what the checks of the provider suites are:
  the stubs-only rule (the kit's BR-20: billing off has no stub, so a request it sends through an
  `IHttpClientFactory` client fails the check) and, once their body has passed, the logging check (the kit's BR-16),
  for the ids, keys and reference the check gave and the webhook bodies it sent.
- The billing-off suite adds no member to `IBillingProviderStub` or `IBillingProviderFixture`, and nothing changes
  for a provider package: the suite is about the library's own null provider.

### Upgrading from 0.4.x

- **Breaking for a provider's stub:** `IBillingProviderStub` has a new member,
  `string SubscriptionEventBody(StubSubscriptionEvent subscriptionEvent)`, which every stub must implement, whether
  or not its package derives the subscription suite. It returns the unsigned body its provider sends for the event:
  the status written exactly as given, a status its provider does not document included; the provider id its
  fixture's settings map the catalog plan and cycle to, or an id of its own they do not map when the plan code is
  null; and the scheduled cancellation as its provider says a subscription is set to cancel at the end of its
  period. The kit signs the body with the fixture's `IWebhookSigner` at the check's clock and hands it to the
  provider's `ReadWebhook` at that time, so the signer and the provider's webhook secret must agree.
- A package that derives the subscription suite also needs its stub to report a `StubAnswer.Status` queued for
  `GetSubscriptionState` exactly as given, as the status of the subscription that call names, and to record in
  `StubCall.CancellationTiming` the timing each `CancelSubscription` request asked for. `IBillingProviderStub.Answer`,
  `StubAnswer.Status` and `StubCall.CancellationTiming` now say so.
- **Breaking for a provider's stub:** `IBillingProviderStub` has two more members, which every stub must implement,
  whether or not its package derives the webhook suite. `string PurchaseEventBody(StubPurchaseEvent purchaseEvent)`
  returns the unsigned body its provider sends for a paid one-off purchase that belongs to no subscription: the
  event id and the purchase id written as given, the provider id its fixture's settings map the catalog product to,
  and one unit, with an amount and a currency its provider sells the product in. Its package must read the signed
  body as an event. `string MalformedEventBody()` returns an unsigned body its provider would never send, which its
  package cannot read as an event: one that is not in the provider's wire format, or lacks what every event of the
  provider carries. Its package must read the signed body Unreadable.
- **Breaking for a provider's fixture:** `IBillingProviderFixture` has a new member,
  `IWebhookSigner SignerWithAnotherSecret { get; }`, which every fixture must implement, whether or not its package
  derives the webhook suite. It signs as `Signer` does, writing the same headers, with a secret of the provider's
  form that is not `WebhookSecret`: the kit cannot make a secret in a provider's form, and the provider under test
  must read what this signer signed as Invalid. A fixture that returns its `Signer` here fails the check of a
  webhook signed with another secret, which names the kit's FR-PL-04.
- A check a package wrote itself over `ConformanceSuite<TFixture>.CheckAsync` is held to the logging check too: once
  its body has passed, it fails, naming the kit's BR-16, when a line its provider logged carries one of
  `CheckContext.Sentinels`, the fixture's `WebhookSecret`, or the value of a setting whose name says it holds a key,
  a secret, a token or a password. No member was added or changed for it.
- A package that derives the webhook suite also needs its `IWebhookSigner` to sign whatever body it is given, at
  whatever time: the stub's malformed body, an empty body and other bodies that are no event, and times a second
  beyond the declared tolerance, before and after the clock. Its `Sign` must write a header under its
  `SignatureHeaderName`, in any case, the one the kit leaves out to send a webhook with no signature header; a
  signer that writes none fails that check, which names the kit's FR-PL-04. And `ProviderCapabilities.WebhookTolerance`
  must be exactly what the package takes, a whole number of seconds where the signer writes its time in seconds:
  the kit signs at that distance from `now` and expects an event, and one second further and expects Invalid.
- **A stub's body builders must now write the reference and the proof.** `StubSubscriptionEvent` and
  `StubPurchaseEvent` have two new init properties, `Reference` and `Proof`, null unless the kit sets them, so a
  stub still compiles; but `SubscriptionEventBody` and `PurchaseEventBody` must write each one that is not null
  exactly as given, a proof that does not verify and an empty one included, where the provider's event carries its
  checkout's metadata back, and write no such field for one that is null. A stub that leaves them out fails every
  check of the reference proof suite that expects a reference.
- **A fixture must now tell its stub the reference proof options.** `IBillingProviderFixture.Register` already
  receives `proofOptions`; the kit now also passes options that are not `ReferenceProofOptions.Default`, and the
  fixture hands them to its stub as well as to its provider. The stub reads a checkout's reference and proof from
  the request under their `ReferenceField` and `ProofField`, to report in `StubCall.Reference` and `StubCall.Proof`
  on the `CreateCheckout` call, unverified, and writes an event's under the same two names. A stub that keeps to
  `ReferenceProofOptions.DefaultReferenceField` and `DefaultProofField` passes the six checks that register with
  the defaults and fails the two that do not, whatever its provider does. `IBillingProviderFixture.Register`,
  `StubCall.Reference`, `StubCall.Proof` and the two event descriptions now say so.
- A package that derives the reference proof suite also needs its stub to answer `StubAnswer.Ok` for a
  `CreateCheckout` that opens a one-off purchase of the catalog product, in every style its declaration lists, as it
  does for a subscription to the catalog plan.
- **Breaking for a provider's fixture:** `IBillingProviderFixture` has a new member,
  `IReadOnlyCollection<string> RequiredSettings(string prefix)`, which every fixture must implement, whether or not
  its package derives the settings suite. It returns the full names, under the prefix, of the settings among its
  `Settings` that the package cannot be registered without, at least one: the kit cannot tell a required setting
  from one the package does without or has a default for (a coupon map, an address to return to), and the settings
  suite leaves out each named one in turn and expects the registration to fail naming it. A fixture that names none,
  or names a setting its `Settings` do not hold, fails that check, which names the kit's FR-PL-02.

## [0.4.0] - 2026-12-15

References `ArturRios.Billing` 0.3.0 and `ArturRios.Billing.Gateway` 0.3.0.

### Added

- `StubNotification.DisputeOutcome`, and the notification check `DisputeAndCardSavingEventsNameTheirObjects` now
  sends the DisputeClosed kind once Won and once Lost and expects `GatewayEvent.DisputeOutcome` to say so
  (FR-GW-08, core FR-GN-09).
- `FakePaymentGateway.Notify` takes the dispute's outcome, required for DisputeClosed (FR-FG-08).

### Upgrading from 0.3.x

- A gateway package's stub writes `StubNotification.DisputeOutcome` into the body of its DisputeClosed kind, as its
  company does, and its gateway reads it into the event.
- A test that notifies DisputeClosed through the fake passes the outcome.

## [0.3.0] - 2026-12-14

References `ArturRios.Billing` 0.2.0 and `ArturRios.Billing.Gateway` 0.2.0.

### Added

- `GatewayOperations.GetSavedMethod`, and the conformance check `SavedMethodsAreReadBackByToken` (FR-GK-21):
  `GetSavedMethodAsync` answers the method whose token it was given when the stub holds it, and Declined when the
  stub answers NotFound. The operation also joins the checks every operation runs.
- `FakePaymentGateway.GetSavedMethodAsync` answers the methods the fake holds, and `HoldSavedMethod` holds a method
  with new card details, so an engine's test can stand in for a company-side card update before notifying
  MethodUpdated (FR-FG-14).

### Upgrading from 0.2.x

- A gateway package's stub answers `GatewayOperations.GetSavedMethod`: Succeeded with a saved method for the token
  asked for, and the usual decline, not-found and failure answers.

## [0.2.0] - 2026-12-12

References `ArturRios.Billing` 0.1.0 and `ArturRios.Billing.Gateway` 0.1.0.

### Added

- `GatewayCapabilities.PreparesCardEntryLocally` declares a gateway that prepares card entry without calling the
  company, as Stripe's Payment Element allows. The decline and failure checks then leave card entry out, and a new
  check, `CardEntryPreparedLocallyNeverReachesTheStub`, asserts card entry answers Succeeded with no stub call
  whatever the stub is programmed to answer.

## [0.1.0] - 2026-12-12

References `ArturRios.Billing` 0.1.0 and `ArturRios.Billing.Gateway` 0.1.0.

### Added

- The repository scaffold: the `ArturRios.Billing.Testing` project, packable at version 0.1.0 and empty so far,
  referencing `ArturRios.Billing` and `ArturRios.Billing.Gateway` 0.1.0; its test project, the CI scripts and
  `yggdrasil.yml`, and the documentation site.
- The extension points a provider plugs into the kit with (UC-01):
  - `IBillingProviderFixture`, which registers the provider under test from settings under the kit prefix and gives
    those settings, the webhook secret, the stub, the signer and the capability declaration;
  - `IBillingProviderStub`, programmed with neutral `StubAnswer`s (`StubAnswerKinds`) per `ProviderOperations` and
    reporting the `StubCall`s it received, and `IWebhookSigner`;
  - `ProviderCapabilities`, the capability declaration with `DocumentedStatus<TState>` entries, whose `Validate()`
    names every fault;
  - `ConformanceCatalog`, the `kit-plan` (monthly and yearly), `kit-product` and `kit-coupon` codes.
- `ConformanceSuite<TFixture>`, the base of every suite: each check runs on a fresh fixture, `FixedClock` and
  `LogCapture`, with the fixture's settings under a fresh kit prefix (`CheckContext`). A check fails, naming the
  rule, when the capability declaration is invalid, when registration fails, when the settings do not map a catalog
  code the check uses, and when the provider sends a request around the stub. Its checks carry the `Unit` category.
- `PaymentGatewayConformance<TFixture>`, the operation suite a gateway package derives (UC-13). Its 19 checks hold
  the gateway, through its stub, to the contract's results (core BR-30 to BR-33), card confirmation modes and saved
  method fields, the Brazilian-card currency rule, the refusals made before any call, idempotency keys, Pix,
  credentials, saved-method removal, the declared method interfaces, settings under the kit prefix, log lines free of
  what the kit used, the package's `IPaymentGatewayFactory`, unknown outcomes after a timeout, confirmations read back
  by id and payments found by reference. A check the declaration makes moot passes without calling the gateway.
  `IPaymentGatewayFixture.Register` now registers the package's factory too.
- `GatewayNotificationConformance<TFixture>`, the notification suite a gateway package derives (UC-14). Its 9 checks
  hold the gateway to core BR-39, BR-40 and BR-46: each declared kind Accepted as its type with the company's event
  id, the object's id and the reference; the tolerance on both sides of `now`; Refused for another body's signature,
  no signature header or an unparseable body; Ignored for the unmapped kind; header names in any case; the same event
  id when read twice; dispute and card-saving events naming their objects; and no throw, and no stub call, on any
  read. The stub builds each body (`IPaymentGatewayStub.NotificationBody`, `StubNotification`), and
  `GatewayCapabilities.VerifiesByReadingBack` lets a package that reads the object back call the stub.
- `FakePaymentGateway`, an in-memory card and Pix gateway a billing engine's tests use instead of a company (UC-15).
  It validates every request as a gateway package does, refuses a card issued in Brazil outside BRL
  (`SetIssuerCountry`), answers scripted results (`Script`, `ScriptActedButUnknown`) or succeeds with generated ids,
  answers a repeated idempotency key with its first result, holds the payments, confirmations and saved methods it
  makes (`CompleteCustomerStep` ends a pending customer step), records every call (`FakeGatewayCall`), and signs the
  notifications it reports (`Notify`). `FakePaymentGatewayFactory` gives back the same fake for the same `account`.
- The extension points a gateway package plugs into the kit with (UC-12): `IPaymentGatewayFixture`;
  `IPaymentGatewayStub`, programmed with neutral `GatewayStubAnswer`s (`GatewayStubAnswerKinds`) per
  `GatewayOperations`, reporting `GatewayStubCall`s, and setting a card's issuing country; and
  `GatewayCapabilities`, with `GatewayMethodInterfaces` and `DocumentedNotificationKind` entries, whose `Validate()`
  names every fault. `GatewayConformanceSuite<TFixture>`, the base of the gateway suites, runs each check as
  `ConformanceSuite` does (`GatewayCheckContext`).
- The test helpers, usable by the suites and by any provider's own tests (UC-11):
  - `ProgrammableHttpHandler`, an `HttpMessageHandler` that answers queued responses matched by method and path,
    simulates a timeout or a network failure with the exceptions `HttpClient` throws for them, answers an unmatched
    request with a server error, and records every request (`RecordedRequest`);
  - `LogCapture`, an `ILoggerProvider` that records every line with its arguments, open scopes and exception
    (`CapturedLog`);
  - `FixedClock`, a `TimeProvider` whose `now` the test sets and moves, and which never reads the system clock.

[Unreleased]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/compare/0.5.0...develop
[0.5.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/compare/0.4.0...0.5.0
[0.4.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/compare/0.3.0...0.4.0
[0.3.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/compare/0.2.0...0.3.0
[0.2.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/compare/0.1.0...0.2.0
[0.1.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/src/tag/0.1.0
