# Technology Stack Document — ArturRios.Billing.Testing

## 1. Purpose

This document is the **single source of truth for the technologies used to build
ArturRios.Billing.Testing** — the runtime platform, language, libraries, cross-cutting concerns and
testing tools, together with the version each is pinned to and the role it plays.

Every other document in this folder **references this document** for technical choices instead of
restating them, so that:

- The domain documents ([Vision](Vision%20Document.md),
  [System Requirements](System%20Requirements%20Document.md),
  [Use Case Specification](Use%20Case%20Specification%20Document.md)) stay focused on *what* the kit
  does.
- The [Operations & Infrastructure Document](Operations%20%26%20Infrastructure%20Document.md) stays
  focused on the repository's structure, build and delivery.
- The [Testing Specification Document](Testing%20Specification%20Document.md) stays focused on *how*
  the kit's own tests are written.
- Technology versions and roles are maintained in exactly **one** place.

> **Rule:** when a technology choice changes, it changes here first. Other documents link to this one
> rather than duplicating the detail.

Versions recorded as **latest stable at implementation time** are a policy, not a gap: the version is
pinned when the foundation is scaffolded, and Renovate keeps every pin current afterwards, as in the
owner's other `ArturRios.*` libraries.

---

## 2. Platform & Language

| Concern | Choice | Notes |
| --- | --- | --- |
| Runtime / framework | **.NET 10**, target `net10.0` | Matches `ArturRios.Billing` and every `ArturRios.*` library. |
| SDK | **.NET SDK `10.0.404`** | The SDK of the CI image the yggdrasil checks run in (`mcr.microsoft.com/dotnet/sdk:10.0.404`, pinned by digest in `yggdrasil.yml`). |
| Language | **C#**, `LangVersion` `latest` | Tracks the newest language version the SDK supports, as in `dotnet-jwt`. |
| Language features | Nullable reference types on; XML documentation file generated | Project-wide, for the package and its tests; the XML file ships in the package. |

---

## 3. Libraries

### 3.1 First-party

| Package | Version | Used by | Role |
| --- | --- | --- | --- |
| **ArturRios.Billing** | `0.1.0` | The kit package | The contract under test: `IBillingProvider`, the neutral records and enums, `ReferenceProof`, `ReferenceProofOptions`, `NullBillingProvider`, `BillingErrorCodes`. Each kit release states the version it references. |
| **ArturRios.Billing.Gateway** | `0.1.0` | The kit package | The gateway contract under test: `IPaymentGateway`, `ICardGateway`, `IPixGateway`, the gateway records and results, `GatewayRequestValidator` and `GatewayErrorCodes`; also what `FakePaymentGateway` implements. Released with `ArturRios.Billing`, at the same version. |

### 3.2 Third-party

| Package | Version | Used by | Role |
| --- | --- | --- | --- |
| **xUnit v3** (core and assertion packages for a test library) | latest stable at implementation time, on the same xUnit v3 line as `xunit.v3.mtp-off` `4.0.3` | The kit package | A run-time dependency: the conformance suites are xUnit test classes, so the package itself carries `[Fact]`, `[Theory]` and `Assert`. |
| **Microsoft.Extensions.DependencyInjection** | latest stable at implementation time, on the .NET 10 line | The kit package | Builds the service collection a provider registers into, and resolves the provider under test from it. |
| **Microsoft.Extensions.Logging.Abstractions** | latest stable at implementation time, on the .NET 10 line | The kit package | The `ILoggerProvider` the log capture implements. |
| **Microsoft.Extensions.Http** | latest stable at implementation time, on the .NET 10 line | The kit package | Lets a fixture route a provider's `IHttpClientFactory` clients through the programmable HTTP handler. |

The kit references **no payment-provider package and no provider SDK**.

---

## 4. Cross-Cutting Technologies

| Concern | Technology | Version | How it is used |
| --- | --- | --- | --- |
| Logging | Microsoft.Extensions.Logging abstractions | see §3.2 | The kit writes no logs of its own; it installs a capturing `ILoggerProvider` around every provider under test. |
| Cryptography | .NET's `System.Security.Cryptography` | the platform's (§2) | Only through `ArturRios.Billing`'s `ReferenceProof`, to compute and check proofs. |
| Error / result model | `ArturRios.Billing`'s `BillingResult<T>` and `WebhookReading`; `ArturRios.Billing.Gateway`'s `GatewayResult<T>` and `NotificationResult` | see §3.1 | What every conformance check asserts on. |
| Configuration | In-memory settings passed as a `Func<string, string?>` | — | The kit never reads environment variables; it hands the provider a settings reader built from the fixture's settings under a prefix the kit chooses. |

---

## 5. Testing Technologies

These are the technologies mandated for the kit's **own** tests. **How** they are applied (naming,
structure, the rule-breaking fakes) is defined in the
[Testing Specification Document](Testing%20Specification%20Document.md); this section is the canonical
list of the tools and versions.

| Concern | Technology | Version | How it is used |
| --- | --- | --- | --- |
| Test framework | `xunit.v3.mtp-off` | `4.0.3` | The test project's framework, as in `dotnet-jwt`. |
| Test runner / SDK | `Microsoft.NET.Test.Sdk` | `18.12.0` | Lets `dotnet test` discover and run the tests. |
| Test runner adapter | `xunit.runner.visualstudio` | `4.0.1` | The xUnit adapter `dotnet test` uses. |
| Coverage collection | `coverlet.collector` | `10.1.1` | Collects coverage in the CI `coverage` check. |
| Coverage report | ReportGenerator (`dotnet-reportgenerator-globaltool`) | `5.6.0` | Turns coverage into the HTML report the docs site serves. |
| Test doubles | Hand-written fakes | — | `NullBillingProvider` and a fake provider with its fixture, stub and signer; deliberately broken variants of them. No mocking library. |

---

## 6. Version Summary

| Category | Package / Tool | Version |
| --- | --- | --- |
| Platform | .NET (`net10.0`) | `10` |
| SDK | .NET SDK | `10.0.404` |
| Language | C# | `latest` |
| First-party | ArturRios.Billing | `0.1.0` |
| First-party | ArturRios.Billing.Gateway | `0.1.0` |
| Test library | xUnit v3 core and assertion packages | latest stable at implementation time |
| Dependency injection | Microsoft.Extensions.DependencyInjection | latest stable at implementation time |
| Logging | Microsoft.Extensions.Logging.Abstractions | latest stable at implementation time |
| HTTP | Microsoft.Extensions.Http | latest stable at implementation time |
| Testing | xunit.v3.mtp-off | `4.0.3` |
| Testing | Microsoft.NET.Test.Sdk | `18.12.0` |
| Testing | xunit.runner.visualstudio | `4.0.1` |
| Coverage | coverlet.collector | `10.1.1` |
| Coverage | ReportGenerator | `5.6.0` |
| Docs site | Hugo, with the repository's own Dart Sass | latest stable at implementation time |
