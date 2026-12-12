# Technology Stack — ArturRios.Billing.Testing

## Platform & Language

C# on .NET 10 (`net10.0`), matching `ArturRios.Billing` and the other `ArturRios.*` libraries.

## Application Type

A test library, shipped as one NuGet package, `ArturRios.Billing.Testing`, which references
`ArturRios.Billing` and `ArturRios.Billing.Gateway`. A provider or gateway package references it from
its test project only; a billing engine's tests reference it for `FakePaymentGateway`. Its tests are abstract xUnit
test classes that a provider's test project derives from.

## Data Storage

None.

## Data Access

None.

## Authentication

None. The kit signs sample webhooks through each provider's signer and checks the reference proof
through the core's signing feature.

## Testing

- **The kit's own tests:** xUnit v3, `[Trait("Category", "Unit")]` and Given-When-Then names, as in
  `dotnet-jwt`. They run the kit against `NullBillingProvider` and against a small fake provider built
  in the test project, including fakes that break a rule on purpose, to prove each kit test fails when
  it should.
- **What the kit ships:** xUnit v3 is a run-time dependency of the package, since its tests are xUnit
  test classes. A provider using the kit therefore uses xUnit, as every `ArturRios.*` library does.

## External Dependencies

- **`ArturRios.Billing`** — the contract under test.
- **xUnit v3** — the test framework the kit's test classes are written in.
- The .NET extension libraries for dependency injection and logging, to build providers under test and
  capture their logs.
- No payment provider: the kit runs against stubs only.

## Deployment

Published to **nuget.org** from `0.1.0`, by the owner's version tag, through the yggdrasil catalog's
`publish.nuget` step. Its versions move on their own, independently of `ArturRios.Billing`'s. CI on
Jenkins through `yggdrasil.yml`; adding the repository to the catalog is the owner's step. A Hugo
documentation site under `docs/`, as in `dotnet-jwt`. Home on Forgejo
(`git.techcraftsmen.net/artur-rios/dotnet-billing-testing`), with a read-only GitHub mirror the owner
sets up.
