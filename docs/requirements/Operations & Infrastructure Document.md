# Operations & Infrastructure Document — ArturRios.Billing.Testing

## 1. Introduction

### 1.1 Purpose

This document captures **cross-cutting platform concerns** for **ArturRios.Billing.Testing** that
fall outside the domain modeled in the [Vision Document](Vision%20Document.md),
[System Requirements Document](System%20Requirements%20Document.md), and
[Use Case Specification Document](Use%20Case%20Specification%20Document.md).

These are capabilities of the *platform* rather than the domain, so they are documented here to keep
the domain documents focused while still tracking the work formally. The specific technologies and
versions this platform is built on are defined once in the
[Technology Stack Document](Technology%20Stack%20Document.md) and referenced from here rather than
duplicated.

### 1.2 Scope

- The technical foundation: repository and solution layout, the package and its test project.
- Configuration: how the kit hands settings to a provider; the kit reads none of its own.
- Logging: what the kit captures, and that it writes nothing itself.
- Environments: local development and CI.
- Build and delivery: the yggdrasil checks, packing, the nuget.org release and the docs site.

---

## 2. Technical Foundation

### 2.1 Overview

The kit is one class library, packed as one NuGet package, with one test project beside it — the layout
of the owner's other `ArturRios.*` libraries, copied from `dotnet-jwt`. The foundation establishes the
solution, the package metadata, the references to `ArturRios.Billing` and `ArturRios.Billing.Gateway`, the test project with its
category rules, the CI scripts and pipeline file, the release flow, and the documentation site. Every use
case adds types to this one package and tests to this one test project.

### 2.2 Solution Architecture

```mermaid
graph TD
    subgraph Package["ArturRios.Billing.Testing (package)"]
        Suites[Suites<br/>conformance test classes]
        Ext[Extensibility<br/>fixture, stub, signer, declaration]
        Helpers[Helpers<br/>HTTP handler, log capture, clock, sentinels]
    end

    subgraph Tests["ArturRios.Billing.Testing.Tests"]
        Fakes[Fakes<br/>conforming and rule-breaking]
        KitTests[Kit tests]
    end

    Suites --> Ext
    Suites --> Helpers
    Suites --> Core[ArturRios.Billing]
    Ext --> Core
    KitTests --> Suites
    KitTests --> Fakes
    Fakes --> Ext
    Fakes --> Helpers
```

### 2.3 Repository Layout

```
dotnet-billing-testing/
├── src/
│   ├── ArturRios.Billing.Testing.sln
│   ├── ArturRios.Billing.Testing.csproj
│   ├── Suites/
│   ├── Extensibility/
│   ├── Helpers/
│   └── Gateway/                                  (Suites/, Extensibility/, Fake/)
├── tests/
│   └── ArturRios.Billing.Testing.Tests.csproj   (+ Fakes/, Suites/, Extensibility/, Helpers/, Gateway/)
├── ci/
│   ├── test.sh
│   ├── coverage.sh
│   ├── pack.sh
│   └── branch-policy.sh
├── docs/
│   ├── initial/         the brainstorm and the informal documents
│   ├── requirements/    these documents
│   ├── content/         the Hugo site's pages
│   └── hugo.toml, package.json, …
├── yggdrasil.yml
├── Dockerfile           the docs site's image
├── CHANGELOG.md
├── CONTRIBUTING.md
├── LICENSE
├── README.md
├── .editorconfig
└── renovate.json
```

### 2.4 Platform Requirements

| ID | Requirement |
| --- | --- |
| IR-01 | The repository shall follow the layout of §2.3: the solution and the package project in `src/`, the test project in `tests/`, the CI scripts in `ci/`. |
| IR-02 | The package project shall target the platform of the [Technology Stack Document](Technology%20Stack%20Document.md), with nullable reference types on and an XML documentation file generated and packed. |
| IR-03 | The package shall have the id `ArturRios.Billing.Testing`, reference `ArturRios.Billing`, `ArturRios.Billing.Gateway` and the run-time libraries of the Technology Stack Document, and reference no provider or gateway package. |
| IR-04 | The test project shall reference the package project and the test tooling of the Technology Stack Document, and every test in it shall carry a `Category` trait. |
| IR-05 | `ci/test.sh` shall restore, verify formatting with `dotnet format --verify-no-changes`, build in Release, and fail when any test has no `Category` trait. The `coverage` check runs it first; it runs no test itself. |
| IR-06 | `ci/coverage.sh` shall run every test once with coverage collected, fail when any test is skipped, and produce the HTML coverage report. |
| IR-07 | `ci/pack.sh` shall pack the package with the version taken from the owner's release tag, and fail when the project's `<Version>` differs from it. |
| IR-08 | `ci/branch-policy.sh` shall fail a `release/x.y.z` pull request into `main` whose `<Version>` is not `x.y.z`. |
| IR-09 | `yggdrasil.yml` shall declare the `coverage` check alone, which runs `ci/test.sh` before the tests (there is no separate `test` check, as in `dotnet-jwt`), the branch policy, the docs deployment fed by `coverage`, and the `publish.nuget` step, in the CI image of the Technology Stack Document. |
| IR-10 | The repository shall carry `CHANGELOG.md` in Keep a Changelog form, `CONTRIBUTING.md` with the release flow, `LICENSE` (Artur Rios Attribution License), `.editorconfig` and `renovate.json`, as `dotnet-jwt` does. |
| IR-11 | A Hugo documentation site under `docs/` shall document the kit's use and serve the coverage report at `/coverage-report/`. |
| IR-12 | The empty test project shall build and `dotnet test src/ArturRios.Billing.Testing.sln` shall pass on a clean clone. |

---

## 3. Configuration

The kit reads **no configuration of its own**: no environment variable, no file, no secret store. It
hands settings to the provider under test in memory.

| Concern | Mechanism | Notes |
| --- | --- | --- |
| Provider settings | In-memory dictionary, offered as a `Func<string, string?>` reader under a fresh kit prefix per check | Built from the fixture's `Settings(prefix, catalog)`. Every key, secret and id in it is a sentinel generated for the check — never a real credential. |
| Reference proof options | `ReferenceProofOptions` passed to the fixture's registration | Default options, and a non-default set for the custom-options check. |
| Package versions | `<Version>` in the project file, matched to the release tag by `ci/pack.sh` | The kit's versions move on their own. |

---

## 4. Logging & Monitoring

The kit **writes no logs**. It installs a capturing logger around the provider under test and audits
what the provider writes.

| Concern | Approach |
| --- | --- |
| Capture | `LogCapture`, an `ILoggerProvider` recording message, arguments, scopes and exception of every line. |
| Audit | After every check, every captured line is searched for the check's sentinel values and bodies. |
| Failure report | A leak fails the check, naming the kind of value leaked, never printing the value itself. |
| Never logged | Customer, subscription and checkout ids, references, keys, secrets and bodies — the rule the audit enforces on providers. |

---

## 5. Environments

| Environment | Purpose | Differences |
| --- | --- | --- |
| Local | Development on the owner's machines | Runs `dotnet test` directly; no coverage report unless `ci/coverage.sh` is run. |
| CI (Jenkins, through yggdrasil) | Every pull request and the release tag | Runs `ci/test.sh` and `ci/coverage.sh` in the pinned SDK image; reports each check to Forgejo as a commit status. |
| nuget.org | Distribution | Receives the package from `publish.nuget` on the owner's version tag. |

No environment needs a payment provider, a credential or a network service: the kit runs against stubs
only.

---

## 6. Build & Delivery

The pipeline is declared in `yggdrasil.yml` and run by Jenkins; adding the repository to the yggdrasil
catalog is the owner's step.

| Stage | Trigger | What it does |
| --- | --- | --- |
| `coverage` | Every pull request | `ci/coverage.sh`: first `ci/test.sh` (restore, format check, Release build, category check), then every test once with coverage; no skipped test; HTML report. There is no separate `test` check. |
| Branch policy | Pull requests | Yggdrasil's common branching rules, plus `ci/branch-policy.sh` on `release/x.y.z` into `main`. |
| Docs deploy | Merges, as configured in the catalog | Builds the Hugo site with the `coverage` report inside it. |
| `publish.nuget` | The owner's annotated version tag on `main` | `ci/pack.sh` packs with the tag's version; the package is pushed to nuget.org. |

Releases follow `CONTRIBUTING.md`: a CHANGELOG pull request into `develop`, then `release/x.y.z` into
`main`, then the owner's tag. A release is confirmed when its version is listed at
`https://api.nuget.org/v3-flatcontainer/arturrios.billing.testing/index.json`.

---

## 7. Traceability

| Platform capability | Requirements |
| --- | --- |
| Solution, package and test project | IR-01 through IR-04 |
| CI scripts and pipeline | IR-05 through IR-09 |
| Repository conventions and docs site | IR-10, IR-11 |
| Clean-clone build | IR-12 |
