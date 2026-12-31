# Testing Specification Document — ArturRios.Billing.Testing

## 1. Purpose

This document defines **how a use case is tested once it has been implemented**. It is a standard to be
followed by any human or agent that builds tests for this project, so that every use case in the
[Use Case Specification Document](Use%20Case%20Specification%20Document.md) receives the same shape of
testing, with the same tools, naming, and structure.

The rule is simple:

> **After a use case is developed, tests are built for it in the same change — before it is
> considered done.** A use case without its tests is incomplete.

The kit is itself made of tests, so this document is about the kit's **own** tests: the ones that prove
each conformance check passes on a provider that keeps the rule and fails on one that breaks it. The
tools and versions used are defined in the [Technology Stack Document](Technology%20Stack%20Document.md);
when the tests run in the delivery flow is defined in the
[Development Workflow Document](Development%20Workflow%20Document.md).

## 2. Testing philosophy

1. **Behavior-driven.** Tests describe *behavior*, not implementation: what a check concludes about a
   provider, not how it reaches its conclusion.
2. **Both directions, every check.** A check is proven twice: it passes against a provider that keeps
   its rule, and it fails — naming the rule — against a fake that breaks exactly that rule. A check
   never proven to fail is not trusted.
3. **Test at the right layer.** Helpers (programmable handler, log capture, fixed clock, sentinels,
   capability validation) are unit-tested directly. Suites are tested by running them against fakes.
4. **Isolation.** Every test builds its own fake provider, fixture, stub and log capture; nothing is
   shared between tests, and no test reads the system clock, the environment or the network.
5. **Same pattern every time.** The workflow in §7 is applied identically to every use case.

## 3. What to test for each use case

| Artifact produced | Test kind | Test location |
| --- | --- | --- |
| A conformance check in a suite | Unit — run against the conforming fake and against the rule-breaking fake for that rule | `tests/Suites/` |
| An extension-point type (`ProviderCapabilities`, `StubAnswer`, `ConformanceCatalog`) | Unit | `tests/Extensibility/` |
| A helper (`ProgrammableHttpHandler`, `LogCapture`, `FixedClock`, `Sentinels`) | Unit | `tests/Helpers/` |
| `BillingOffConformance` | Unit — run as-is against `NullBillingProvider`, and against a billing-off double that breaks its rule | `tests/Suites/` |
| A gateway check in `PaymentGatewayConformance` or `GatewayNotificationConformance` | Unit — run against `FakePaymentGateway` through a fake gateway fixture, and against the rule-breaking gateway fake for that rule | `tests/Gateway/Suites/` |
| A gateway extension-point type (`GatewayCapabilities`, `GatewayStubAnswer`) | Unit | `tests/Gateway/Extensibility/` |
| `FakePaymentGateway` | Unit — its scripting (unknown outcomes that acted, pending confirmations included), recording, idempotency, issuer country, look-up by reference and signed notifications | `tests/Gateway/Fake/` |

Deliberately **not** tested: the interfaces themselves (`IBillingProviderFixture`,
`IBillingProviderStub`, `IWebhookSigner`), which have no behavior, and plain records with no logic beyond
their fields.

## 4. Test project layout

The test tree mirrors the source tree; a production type `X` is tested by `XTests`.

```
src/
├── ArturRios.Billing.Testing.csproj
├── ArturRios.Billing.Testing.sln
├── Suites/            ConformanceSuite, BillingResultConformance, CheckoutConformance, …
├── Extensibility/     IBillingProviderFixture, IBillingProviderStub, IWebhookSigner,
│                      ProviderCapabilities, StubAnswer, StubCall, ConformanceCatalog
├── Helpers/           ProgrammableHttpHandler, LogCapture, FixedClock, Sentinels
└── Gateway/
    ├── Suites/        PaymentGatewayConformance, GatewayNotificationConformance
    ├── Extensibility/ IPaymentGatewayFixture, IPaymentGatewayStub, GatewayCapabilities,
    │                  GatewayStubAnswer, GatewayStubCall, GatewayOperations
    └── Fake/          FakePaymentGateway
tests/
├── ArturRios.Billing.Testing.Tests.csproj
├── Fakes/             FakeBillingProvider, FakeFixture, FakeStub, FakeSigner,
│                      and one rule-breaking variant per rule (e.g. ThrowsOnServerErrorFixture)
├── Suites/            CheckoutConformanceTests, …   (one file per suite)
├── Extensibility/     ProviderCapabilitiesTests, …
├── Helpers/           ProgrammableHttpHandlerTests, LogCaptureTests, FixedClockTests, SentinelsTests
└── Gateway/           Fakes/ (FakeGatewayFixture, rule-breaking gateway fakes), Suites/,
                       Extensibility/, Fake/ (FakePaymentGatewayTests)
```

## 5. Naming & structure

Every test is named with the **Given-When-Then** pattern, as in `dotnet-jwt`:

```
GivenAProviderThatThrowsOnServerError_WhenTheResultSuiteRuns_ThenTheCheckFailsNamingCoreBr01
```

Every test carries a category trait and follows the Given/When/Then shape:

```csharp
[Trait("Category", "Unit")]
public class BillingResultConformanceTests
{
    [Fact]
    public async Task GivenAProviderThatThrowsOnServerError_WhenTheResultSuiteRuns_ThenTheCheckFailsNamingCoreBr01()
    {
        // Given: the result suite, derived over a fixture whose provider throws on a 5xx
        var suite = new BillingResultConformanceOver<ThrowsOnServerErrorFixture>();

        // When: the server-error check runs
        var failure = await Record.ExceptionAsync(() => suite.ServerErrorIsUnavailable());

        // Then: it fails, and says which rule was broken
        Assert.Contains("BR-01", failure?.Message);
    }
}
```

## 6. Unit testing standard

### 6.1 Scope of a unit test

One test exercises one check, or one helper behavior, through the kit's public API. A suite test
invokes a check method directly on a suite derived over a fake fixture, and asserts either that it
completes or that it throws xUnit's assertion failure with the expected rule in its message. A test
never reaches into a suite's private members.

### 6.2 Test doubles

Hand-written fakes only, in `tests/Fakes/`; no mocking library is introduced.

| Collaborator | Double |
| --- | --- |
| A conforming provider | `FakeBillingProvider`, with `FakeFixture`, `FakeStub` and `FakeSigner` |
| A provider breaking one rule | A rule-breaking fixture deriving from `FakeFixture` and changing exactly one behavior |
| Billing off | The real `NullBillingProvider` from `ArturRios.Billing` |
| A billing off breaking the rule | `FakeBillingOffProvider`, which a fixture deriving from `FakeFixture` registers in place of the library's |
| Time | The kit's own `FixedClock` |
| HTTP | The kit's own `ProgrammableHttpHandler` |

### 6.3 Coverage per unit

For each check, walk this list:

- [ ] It passes against `FakeFixture`.
- [ ] It fails against the rule-breaking fake for its rule, and the failure names that rule.
- [ ] Each capability that changes its expectation (style, cancel capability, a status, the tolerance)
      is tested both ways.
- [ ] Its boundary is tested at the edge — the tolerance exactly, and one second beyond it; a reference
      of 200 and of 201 characters; a quantity of 1 and of 0.
- [ ] It leaves no sentinel in the log capture when it passes.

For each helper: the happy path, each queued failure kind, and each recorded field.

## 7. Per-use-case workflow

Apply this every time:

1. Read the use case's main flow and every `AF-xx`.
2. For each check the use case adds, write the rule-breaking fake for its rule.
3. Write the failing test that runs the check against the conforming fake, then the one against the
   rule-breaking fake.
4. Implement the check until both pass.
5. Add the boundary and capability variants from §6.3.
6. Run the full suite and fix until green.

## 8. Running the suites

```bash
dotnet test src/ArturRios.Billing.Testing.sln
```

| Suite | Command |
| --- | --- |
| Unit | `dotnet test src/ArturRios.Billing.Testing.sln --filter "Category=Unit"` |
| Everything, with coverage (as CI) | `ci/coverage.sh` |

Every test carries `[Trait("Category", "Unit")]`; CI's `coverage` check fails on a test with no category
and on any skipped test. No coverage threshold is set: every test must run
and pass.
