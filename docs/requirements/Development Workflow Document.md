# Development Workflow Document — ArturRios.Billing.Testing

## 1. Purpose

This document defines **how a use case moves from backlog to merged** — the branch, the issue status
transitions, the review gates, the testing gate, and the pull request. It is the standard every
contributor (human or agent) follows so that each use case in the
[Use Case Specification Document](Use%20Case%20Specification%20Document.md) is delivered the same way.
It is the normative form of the operational [Workflow](../initial/Workflow.md), which an implementer
follows step by step; where the two could differ, the Workflow wins.

It complements the [Testing Specification Document](Testing%20Specification%20Document.md), which
defines *how* the tests themselves are written; this document defines *when* they happen in the
delivery flow.

> **One use case = one branch = one issue = one pull request.**

The repository lives on Forgejo at `git.techcraftsmen.net/artur-rios/dotnet-billing-testing`, with a
read-only mirror on GitHub. Issues, milestones and pull requests are on Forgejo. Only the billing
libraries are worked on in this repository's sessions; this repository starts once `ArturRios.Billing`
has a version it can reference, and its versions move on their own.

## 2. Workflow at a glance

```mermaid
flowchart TD
    A["Pick a use case<br/>(issue in Todo)"] --> S["Load the specifications"]
    S --> R["Refine design and plan"]
    R --> G1{"Approved?"}
    G1 -->|No| R
    G1 -->|Yes| B["Create branch from develop<br/>feature/uc-##-use-case-name"]
    B --> C["Move issue → In Progress"]
    C --> D["Implement, test-first"]
    D --> G2{"Approved to enter Testing?"}
    G2 -->|No| D
    G2 -->|Yes| E["Move issue → Testing"]
    E --> G["Run the full suite"]
    G --> H{All pass?}
    H -->|No| I["Fix code / tests"]
    I --> G
    H -->|Yes| G3{"Approved to open the PR?"}
    G3 -->|Yes| J["Open pull request into develop"]
    J --> K["Human review"]
    K --> L{Approved?}
    L -->|Changes requested| I
    L -->|Yes| M["Human merges into develop<br/>and deletes the branch"]
    M --> G4{"Approved to close?"}
    G4 -->|Yes| N["Move issue → Done and close it"]
```

Every diamond marked "Approved" is a **stop**: the implementer shows what the stage produced and waits
for an explicit go-ahead. The only status change made without asking is **Todo → In Progress**, right
after the branch is created.

## 3. Issue status lifecycle

| Order | Status | Set when |
| --- | --- | --- |
| 1 | **Todo** | The use case has not been started (default). |
| 2 | **In Progress** | A branch has been created and implementation has begun. Set without asking. |
| 3 | **Testing** | Implementation is finished and approved; the suite is being run and fixed until green. |
| 4 | **Done** | The pull request has been reviewed and merged, and closing is approved; the issue is then **closed**. |

An issue only ever moves **forward** during normal flow. If review requests changes, work continues on
the same branch (still linked to the same issue) until tests pass again and the pull request is
re-reviewed.

## 4. Step-by-step

### Step 1 — Load the specifications

Work starts when a use case is named by its identifier, e.g. `UC-03`; an ambiguous or missing
identifier is asked about first. One pass handles exactly **one** use case. Read, from disk:

- the use case in the [Use Case Specification Document](Use%20Case%20Specification%20Document.md) —
  actors, pre/postconditions, main flow and every `AF-xx`;
- its traced requirements in the [System Requirements Document](System%20Requirements%20Document.md),
  with the data model and the public API surface;
- the [Testing Specification Document](Testing%20Specification%20Document.md) and the
  [Technology Stack Document](Technology%20Stack%20Document.md);

then locate the use case's issue.

### Step 2 — Refine the design and plan (gate)

Turn the specification into a concrete design for this codebase — the types, members and helpers
needed, and how each alternative flow maps to a check's assertion or failure — grounded in the
repository's existing patterns. Write it up as a step-by-step plan, sequenced test-first. **Present the
design and plan and wait for approval before writing any code.**

### Step 3 — Branch from `develop` and move the issue to **In Progress**

Every use case is implemented on its own branch, created from an up-to-date `develop`:

```bash
git switch develop
git pull
git switch -c feature/uc-02-check-billing-results
```

**Branch naming pattern:**

```
feature/uc-##-use-case-name
```

`##` is the zero-padded use case number; `use-case-name` is its name in lower-case kebab-case.

| Use case | Branch |
| --- | --- |
| UC-01: Plug a provider into the kit | `feature/uc-01-plug-a-provider-into-the-kit` |
| UC-02: Check billing results | `feature/uc-02-check-billing-results` |
| UC-11: Provide the test helpers | `feature/uc-11-provide-the-test-helpers` |

Then set the issue to **In Progress** — the one transition made without asking.

### Step 4 — Implement

Implement the approved plan: the main flow and every alternative flow. Write the failing test first,
then the code. All commits go on the branch, in lowercase Conventional Commits.

### Step 5 — Pause, then move the issue to **Testing** (gate)

When the implementation is code-complete, **stop and ask**, summarizing what was built. Only after
approval, set the issue to **Testing**.

### Step 6 — Test until green

Following the [Testing Specification Document](Testing%20Specification%20Document.md):

1. Complete the tests for the main flow and each applicable `AF-xx` alternative flow.
2. **Run the full suite** (`dotnet test src/ArturRios.Billing.Testing.sln`).
3. **Fix** any failures — in the implementation or the tests.
4. **Re-run**, and repeat until every test passes.

A use case does not leave the Testing stage until the full suite is green. Report the results, and
**stop and ask** before opening the pull request.

### Step 7 — Open a pull request (gate)

After approval, add the use case's user-visible change to `CHANGELOG.md` under `[Unreleased]`, push the
branch and open a pull request from `feature/uc-##-…` into `develop`. The description references the
use case and its issue (e.g. `Closes #<issue-number>`).

### Step 8 — Human review and merge

- The pull request is **reviewed by a human**. Requested changes are addressed on the same branch
  (back to Step 6 whenever code changes, so the suite stays green).
- Once approved, a human **merges the pull request**, with a merge commit.
- The **branch is deleted** after the merge.

> Review, merge and branch deletion are **human actions**. An agent may prepare and push the pull
> request, but must not self-approve, merge, or delete the branch.

### Step 9 — Close the issue (gate)

After the merge, **ask** before finishing; then set the issue to **Done** and **close** it.

## 5. Releases

Releases are the owner's call and follow `CONTRIBUTING.md`: a CHANGELOG pull request into `develop`,
then `release/x.y.z` into `main`, and the owner's annotated version tag on the merge commit, which
publishes the package to nuget.org. Each release's CHANGELOG entry states the `ArturRios.Billing`
version the kit references. A release is confirmed when its version is listed at
`https://api.nuget.org/v3-flatcontainer/arturrios.billing.testing/index.json`.

## 6. Definition of Done

A use case is done only when **all** of the following hold:

- [ ] Implemented on a `feature/uc-##-use-case-name` branch created from `develop`.
- [ ] Main flow and every alternative flow from the specification are implemented.
- [ ] Tests cover it per the Testing Specification.
- [ ] The full test suite passes.
- [ ] `CHANGELOG.md` has the change under `[Unreleased]`.
- [ ] A pull request was reviewed by a human and merged.
- [ ] The branch was deleted.
- [ ] The issue is in **Done** and closed.

## 7. References

- [Workflow](../initial/Workflow.md) — the operational form of this process.
- [Use Case Specification Document](Use%20Case%20Specification%20Document.md) — the use case definitions and their flows.
- [Testing Specification Document](Testing%20Specification%20Document.md) — how the tests are written.
- [System Requirements Document](System%20Requirements%20Document.md) — functional/non-functional requirements.
- [Technology Stack Document](Technology%20Stack%20Document.md) — technologies and versions used.
