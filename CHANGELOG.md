# Changelog

All notable changes to `ArturRios.Billing.Testing` are recorded in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- The repository scaffold: the `ArturRios.Billing.Testing` project, packable at version 0.1.0 and empty so far,
  referencing `ArturRios.Billing` and `ArturRios.Billing.Gateway` 0.1.0; its test project, the CI scripts and
  `yggdrasil.yml`, and the documentation site.
- The test helpers, usable by the suites and by any provider's own tests (UC-11):
  - `ProgrammableHttpHandler`, an `HttpMessageHandler` that answers queued responses matched by method and path,
    simulates a timeout or a network failure with the exceptions `HttpClient` throws for them, answers an unmatched
    request with a server error, and records every request (`RecordedRequest`);
  - `LogCapture`, an `ILoggerProvider` that records every line with its arguments, open scopes and exception
    (`CapturedLog`);
  - `FixedClock`, a `TimeProvider` whose `now` the test sets and moves, and which never reads the system clock.

[Unreleased]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing/commits/branch/develop
