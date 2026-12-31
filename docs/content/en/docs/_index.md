---
title: Documentation
linkTitle: Documentation
weight: 20
description: >-
  The conformance test kit of the ArturRios.Billing family: the contract tests every billing provider and payment gateway runs, and an in-memory payment gateway for billing engines' tests.
---

`ArturRios.Billing.Testing` holds every provider package to the `ArturRios.Billing` contract, and every
gateway package to the `ArturRios.Billing.Gateway` contract, with one set of tests each runs against its own
stubbed API. It also ships `FakePaymentGateway`, an in-memory gateway a billing engine tests against instead
of a payment company.

| Package | What it is |
| --- | --- |
| `ArturRios.Billing.Testing` | The conformance suites, the extension points a provider or gateway implements to plug in (fixture, stub, signer, capability declaration), the test helpers they are built on, and `FakePaymentGateway`. |

> The kit is on nuget.org, at `0.4.0`, with the plug-in points and the gateway checks. The provider
> checks are built and ship in the next release: until it is published, this page describes what the
> kit will hold for those, and the
> [specifications](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/src/branch/develop/docs/requirements)
> are the reference.

## Requirements

- .NET 10.0 or later

## Installation

Add the kit to a provider's or gateway's **test project** only, never to the package itself:

```bash
dotnet add package ArturRios.Billing.Testing
```

## Legal Details

This project is licensed under the [Artur Rios Attribution License](https://github.com/artur-rios/dotnet-billing-testing/blob/main/LICENSE). It is free and open source: you may view, use, fork, modify, and extend it, provided you credit the author, Artur Rios, with a link to [artur-rios.tech](https://artur-rios.tech) or [github.com/artur-rios](https://github.com/artur-rios).
