# Changelog

All notable changes to Softly are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Security

- Mask credentials after the `Token` and `ApiKey` authorization schemes and in `X-Auth-Token` headers.

### Fixed

- A command in a bug report, such as the `curl` command of Fetchly, can be pasted into a terminal when it has a cookie or an API key header. Masking took the closing quote and the backslash at the end of the line along with the value. The value is masked as before.

### Security

- Python: a list, dictionary or tuple under a name such as `passwords` or `cookies` in a dataclass, and a value such as `UUID('...')` under `token`, are masked in reports. Python 0.1.0 shows them.

## [1.2.1] - 2026-12-30

### Security

- When two objects or JSON texts differ, the list of differences no longer shows the values of names such as `password` and `token`. The rest of the report masked them already.

## [1.2.0] - 2026-12-30

### Added

- A failed test ends in a bug report that can be pasted into a work item without editing: a title, the steps, expected and actual results, a link to the failed line, the commit, the build and the environment. It is Markdown, and secrets in it are masked. The adapters also write one to the test output when an exception or another assertion fails the test, except with xUnit v2. See [Bug reports from failed tests](docs/bug-reports.md).
- `BaseLog.Step` describes what a test does, and `BaseLog.AddReportSection` adds evidence that is only read when the test fails.
- `SOFTLY_BUG_REPORT_FILE` adds every report to a file. With the job summary of GitHub Actions, each report gets a copy button.
- `BugReport.SetEnvironment` names the tested system, such as its address and version.
- `BaseLog.ThrowIfFailed(BugReportInfo)`, `BaseLog.WriteBugReport` and `BugReport.Create` for other test frameworks.

### Changed

- The adapters fail a test with the bug report instead of the short list. Set `SOFTLY_BUG_REPORTS=false` to keep the list. `ThrowIfFailed()` without arguments has not changed.
- The packages link to [softly.o0lp.com](https://softly.o0lp.com).

### Fixed

- Secrets such as `password=...` are masked anywhere in a text, not only in URLs and connection strings. Cookie and API key headers, user names and passwords in URLs, JSON web tokens and GitHub tokens are masked too. In JSON, so are names that end in a sensitive word, such as `userPassword`, and whole lists and objects under such a name.

## [1.1.1] - 2026-12-26

### Fixed

- With NUnit 5, a failed soft assertion no longer hides an exception or a failed `Assert` later in the same test. The test now reports both, as it does with NUnit 3 and 4.

## [1.1.0] - 2026-12-26

### Added

- Failed assertions show the test source file and line, in the failure message, the log, `BaseConsoleLog.SourceLocation` and `AssertionFailure.SourceLocation`. Set `AssertionOptions.IncludeSourceLocation` to `false` to turn it off. Helpers marked `[StackTraceHidden]` are skipped.
- Fluent assertions for sequences (`ContainsAll`, `HasNoDuplicates`, `IsInOrder`, `IsInDescendingOrder`, `NoneSatisfy`), dictionaries (`HasKey`, `DoesNotHaveKey`, `HasEntry`), dates (`IsOnOrBefore`, `IsOnOrAfter`), strings (`HasLength`, `DoesNotMatch`), `TimeSpan`, `Guid`, `Uri` and `HttpResponseMessage`, plus `IsOneOf` for any value.
- `IsJsonEquivalentTo` compares JSON text by content, and `IsEquivalentToIgnoring` is a fluent structural comparison with ignored members.
- `JsonLogFormatter` writes machine-readable reports.
- `TestLogs.RequireScope` (or `SOFTLY_REQUIRE_SCOPE=true`) makes assertions throw when no test log is active, so a test that forgot its adapter cannot pass silently.
- The MSTest and NUnit adapters attach existing files registered with `BaseLog.AddResultFilePath` to the test result.

### Changed

- Failed sequence comparisons list up to ten differences, showing complex elements as JSON.
- Dates in assertion text use `yyyy-MM-dd HH:mm:ss` with fractional seconds when present, so values less than a second apart no longer look equal.

### Fixed

- NUnit no longer prints the full failure list twice.
- `Info` and `Write` output reaches the test output in the MSTest, NUnit and xUnit v2 adapters. It was dropped before.
- A report that cannot be written no longer hides the assertion failures of the same test.
- A regular expression timeout, or a null string list, is recorded as a soft failure instead of stopping the test.
- Secrets are also masked in camelCase and hyphenated names such as `accessToken`, numeric JSON values, JSON nested in strings, connection strings, `Authorization` headers and bearer tokens, and in unexpected exceptions inside `Soft` blocks.
- Numbers in assertion text use the same format in every culture.
- Sequence assertions enumerate the sequence once.

## [1.0.0] - 2026-12-24

### Changed

- Rename the MSTest base class to `SoftlyMSTest`. `SoftlyMSTestTest` remains available as an obsolete compatibility class that directs consumers to migrate.

## [0.5.0] - 2026-12-24

### Added

- Add named `HttpStatusCode` fluent assertions for registered HTTP statuses, reserved 306 and 418, and .NET status aliases.

## [0.4.0] - 2026-12-18

### Added

- Add .NET Standard 2.0 assets so Softly packages can be consumed by .NET Framework 4.6.1 and later.

## [0.3.2] - 2026-12-17

### Fixed

- Format generic equality operands once and keep diagnostic formatting failures from interrupting soft assertions.

## [0.3.1] - 2026-12-17

### Fixed

- Preserve structural enum comparisons, numeric BigInteger diagnostics, soft handling of cyclic values, and consistent float tolerance across targets.

## [0.3.0] - 2026-12-17

### Added

- `Softly` and `Softly.NUnit` now target .NET Standard 2.1 (Unity, NUnit 3.x). The numeric assertions use `IComparable<T>`/`IConvertible` there instead of `INumber<T>`, so `BigInteger` and `Half` are not supported on that target.
- `IsEqualTo`/`IsNotEqualTo` now accept any type (bool, enums, structs, records), not only numbers.

### Changed

- Generic equality failures and structural (`IsEquivalentTo`) failures show enum names instead of numbers.

## [0.2.1]

### Fixed
- Test log scopes restore their parent independently in each execution context without accumulating disposed scopes, keeping xUnit v3 asynchronous cleanup isolated until it completes.
- Invalid custom log redactors mask the affected text and emit a warning instead of interrupting assertions or leaving null log values.
- Negative `MaxDetailLength` values are rejected when options are configured.
- Structural object comparisons record serialization and comparison errors as assertion failures instead of throwing.

## [0.2.0]

### Added
- `Softly.XUnit.V3` package: xUnit v3 adapter (`Softly.XUnit.V3.SoftlyXUnitTest`) using `Xunit.ITestOutputHelper`. `Softly.XUnit` remains the xUnit v2 adapter.
- The xUnit v3 adapter supports asynchronous cleanup via `OnDisposeAsync()` and forwards partial and informational writes to test output.

## [0.1.1]

### Fixed
- `LogSanitizer` no longer throws `RegexMatchTimeoutException` when redaction stalls on a loaded machine: the timeout is 5 seconds and a timeout masks the whole text instead of failing the assertion.

## [0.1.0]

First public release.

### Added
- Packages: `Softly` (core), `Softly.MSTest`, `Softly.NUnit` and `Softly.XUnit`, multi-targeting net8.0, net9.0, net10.0 and net11.0.
- Assertions: HTTP status helpers, richer sequence and enum checks, dictionaries (`VerifyDictionary`), `Guid`, `TimeSpan`, `Uri`, `HttpResponseMessage`, `DoesNotThrow`, `ThrowsWithMessage` and `EventuallyAsync` polling.
- `IsEquivalentTo` structural comparison with ignored members, sequence assertions on string lists, and `Assertions.Soft`/`SoftAsync` step blocks.
- `SoftlyAssume` for MSTest and NUnit, and `AssertionOptions.OnFailure` hooks for attaching evidence.
- Txt report formatter and per-test log files (`SoftlyLogFiles`, `ILogFormatter`, `BaseLog.ToReport`).
- `AssertionOptions.RedactSensitiveValues`, `Redact` and `MaxDetailLength` to mask secrets and cap log size.
- Test suites for MSTest, NUnit and xUnit, each running about 8,000 data-driven scenarios from one shared catalog (`src/Softly.TestCases`) plus framework-specific behavior tests.
- PR validation, tag-driven NuGet publishing with build provenance attestations and CycloneDX SBOMs, CodeQL, Dependabot and package validation.
- SECURITY, CONTRIBUTING, Code of Conduct, issue and PR templates, and third-party notices.

### Changed
- Test-framework code moved out of `Softly` into `Softly.MSTest`.
- The MSTest adapter types are named `SoftlyMSTestTest` and `SoftlyMSTestLifecycle`, matching the NUnit and xUnit adapters (`SoftlyNUnitTest`, `SoftlyXUnitTest`).
- Explicit `BaseLog` assertions record on that log and mirror into the active scope.
- Assertion `message` arguments are optional on every method and default to the caller expression.
- Replaced Newtonsoft.Json with System.Text.Json; `Softly` has no third-party dependencies. `NullValueHandling` and `Formatting` are now Softly's own enums in the `Softly` namespace.
- Log file names replace Windows-reserved characters on every OS, so names are identical across platforms.
- JSON serializer options are cached and reused, which speeds up object and equivalence assertions.

[Unreleased]: https://github.com/o0lp/Softly/compare/v1.2.1...HEAD
[1.2.1]: https://github.com/o0lp/Softly/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/o0lp/Softly/compare/v1.1.1...v1.2.0
[1.1.1]: https://github.com/o0lp/Softly/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/o0lp/Softly/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/o0lp/Softly/compare/v0.5.0...v1.0.0
[0.5.0]: https://github.com/o0lp/Softly/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/o0lp/Softly/compare/v0.3.2...v0.4.0
[0.1.0]: https://github.com/o0lp/Softly/releases/tag/v0.1.0
