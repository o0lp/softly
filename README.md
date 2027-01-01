# Softly

![Softly](https://raw.githubusercontent.com/o0lp/Softly/main/icon.png)

[![CI](https://github.com/o0lp/Softly/actions/workflows/ci.yml/badge.svg)](https://github.com/o0lp/Softly/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Softly.svg)](https://www.nuget.org/packages/Softly)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/o0lp/Softly/blob/main/LICENSE)
[![Sponsor](https://img.shields.io/badge/sponsor-GitHub%20Sponsors-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/o0lp)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/greggismonb)

Soft assertions for .NET test automation. Softly records every assertion failure instead of stopping at the first one, and fails the test once at the end with a bug report that you can paste into your tracker as it is.

**[Website and guides](https://softly.o0lp.com)**

Also for [Python](https://github.com/o0lp/softly/tree/main/python) (`pip install softly`) and [TypeScript](https://github.com/o0lp/softly/tree/main/typescript) (`npm install --save-dev @o0lp/softly`), with the same checks and the same bug report. This page is about .NET.

> **Support Softly.** Softly is free and MIT licensed. If it saves your team time, please consider [sponsoring on GitHub](https://github.com/sponsors/o0lp) or [buying me a coffee](https://buymeacoffee.com/greggismonb). Sponsorship funds maintenance, new assertions and faster issue response.

```csharp
using Softly.Extensions;

response.StatusCode.IsOk();
order.Total.IsEqualTo(10, "order total");
order.Items.HasCount(3, "line items");
"ready".StartsWithText("re", "status text");
```

If the first line fails, the other three still run, and the test reports all failures together:

```text
===== BUG REPORT: copy everything below this line =====

# OrderTests.Checkout: response.StatusCode (expected OK, but was InternalServerError) and 1 more

- **Test:** `Shop.OrderTests.Checkout`
- **Failed:** 2026-12-30 01:00:03 UTC

## Steps to reproduce

1. Put three chairs in the cart
2. Pay with a test card
3. To do all of this automatically, run the test: `dotnet test --filter "FullyQualifiedName=Shop.OrderTests.Checkout"`

## Failure 1 of 2: response.StatusCode

**Expected:** `OK`

**Actual:** `InternalServerError`

Checked at [`tests/OrderTests.cs:21`](https://github.com/acme/shop/blob/0123456/tests/OrderTests.cs#L21).
...
```

### Failures you can paste into a bug

That output is a finished bug report. Copy it from your build log and paste it into GitHub, Azure DevOps or Jira without editing: it has a title, the steps, expected and actual results, a link to the failed line, the commit, the build and the environment, with common secrets masked. On GitHub, the job summary can show every report with a copy button. See [Bug reports from failed tests](https://github.com/o0lp/Softly/blob/main/docs/bug-reports.md).

## Packages

| Package | Purpose |
|---|---|
| `Softly` | Framework-independent assertions, logging, redaction and txt report/log-file output. |
| `Softly.MSTest` | MSTest adapter: `SoftlyMSTest`, `SoftlyMSTestLifecycle` and `SoftlyAssume`. |
| `Softly.NUnit` | NUnit adapter: `SoftlyNUnitTest`, `SoftlyNUnitLifecycle` and `SoftlyAssume`. |
| `Softly.XUnit` | xUnit v2 adapter: `SoftlyXUnitTest`. |
| `Softly.XUnit.V3` | xUnit v3 adapter: `SoftlyXUnitTest` (namespace `Softly.XUnit.V3`). |

Install `Softly` plus the adapter for your test framework:

```powershell
dotnet add package Softly.MSTest   # or Softly.NUnit / Softly.XUnit / Softly.XUnit.V3
```

`Softly.MSTest` needs MSTest 4.5.3 or later. With an older `MSTest.TestAdapter`, `dotnet test` finds no tests.

Packages target .NET Standard 2.0, .NET Standard 2.1, and .NET 8, 9, 10 and 11. The .NET Standard 2.0 assets are intended for compatible hosts including .NET Framework 4.6.1 and later and Unity 2021.2+ (Test Framework with NUnit 3.x). CI runs a .NET Framework 4.8-targeted installed-package smoke test on the Windows runner's installed runtime and exercises the .NET Standard assets on .NET 8; it does not test a .NET Framework 4.6.1 runtime or Unity. A consumer targeting .NET Framework 4.6.1 receives unsupported-framework warnings from the System.Text.Json 8 dependencies, so support on that runtime remains unverified. `Softly` has no third-party dependencies on .NET 8+ (JSON uses `System.Text.Json`; the .NET Standard builds add the `System.Text.Json` package).

On .NET 7+ the numeric assertions (`IsGreaterThan`, `IsInRange`, `IsCloseTo` and so on) accept any `INumber<T>`, including `BigInteger` and `Half`. On .NET Standard they accept the built-in numeric types (`int`, `long`, `double`, `decimal` and so on) but not `BigInteger`.

## Documentation

- [Getting started](https://github.com/o0lp/Softly/blob/main/docs/getting-started.md)
- [Assertions](https://github.com/o0lp/Softly/blob/main/docs/assertions.md)
- [Framework adapters](https://github.com/o0lp/Softly/blob/main/docs/framework-adapters.md)
- [Bug reports from failed tests](https://github.com/o0lp/Softly/blob/main/docs/bug-reports.md)
- [Logging and diagnostics](https://github.com/o0lp/Softly/blob/main/docs/logging.md)
- [Moving from other assertion libraries](https://github.com/o0lp/Softly/blob/main/docs/migration.md)
- [Troubleshooting](https://github.com/o0lp/Softly/blob/main/docs/troubleshooting.md)
- [API reference map](https://github.com/o0lp/Softly/blob/main/docs/api-reference.md)

## Why Softly

Test frameworks and assertion libraries can also collect failures, but only inside a block you open for it. Softly collects them for the whole test, and logs passing checks too.

| | Collects failures | Works in | Log of every check | Failure is a finished bug report |
|---|---|---|---|---|
| **Softly** | Whole test, by default | MSTest, NUnit, xUnit v2 and v3, or your own runner | Console, txt or JSON, with common secrets masked | Yes |
| Plain `Assert` | No, stops at the first | Its own framework | No | No |
| MSTest `Assert.Scope()` | Inside a `using` block; [experimental](https://learn.microsoft.com/dotnet/core/testing/unit-testing-mstest-writing-tests-assertions) | MSTest | No | No |
| NUnit and xUnit `Assert.Multiple` | Inside the block | Its own framework | No | No |
| FluentAssertions and AwesomeAssertions `AssertionScope` | Inside a `using` block | Any framework | No | No |

Softly is not the best fit when you want one hard assertion per test, or need the very large assertion catalog of FluentAssertions.

## Quick start

### MSTest

Inherit from `SoftlyMSTest`. It creates an isolated log per test, writes output to the MSTest result and fails cleanup if any soft assertion failed.

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Softly;
using Softly.Extensions;
using Softly.MSTest;

[TestClass]
public sealed class ExampleTests : SoftlyMSTest
{
    [TestMethod]
    public void ValuesAreChecked()
    {
        "ready"
            .StartsWithText("re", "starts with text")
            .EndsWithText("dy", "ends with text");
        42.IsGreaterThan(0, "sample number is positive");
        new[] { "a", "b" }.ContainsValue("a", "expected item is present");
        Assertions.Verify(42, Logging).IsGreaterThan(0, "explicit logger");
    }
}
```

To keep your own base class, call `SoftlyMSTestLifecycle` from your hooks instead:

```csharp
[TestClass]
public sealed class ExampleTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void InitializeSoftly() => SoftlyMSTestLifecycle.Initialize(TestContext);

    [TestCleanup]
    public void CleanupSoftly() => SoftlyMSTestLifecycle.Cleanup();
}
```

### NUnit

```csharp
public sealed class ExampleTests : SoftlyNUnitTest   // [SetUp]/[TearDown] fail the test once
{
    [Test]
    public void ValuesAreChecked() => "ready".IsEqualTo("ready");
}
```

### Unity (NUnit 3)

Unity's Test Framework ships NUnit 3 on Mono. Install `Softly` and `Softly.NUnit` (for example with NuGetForUnity, which also restores `System.Text.Json` and its dependencies), then use the same `SoftlyNUnitTest` workflow as for NUnit. CI runs the NUnit suite against the .NET Standard 2.0 build with NUnit 3.14 on .NET 8. It has not been run inside the Unity editor itself.

### xUnit (v2)

```csharp
public sealed class ExampleTests : SoftlyXUnitTest    // Dispose fails the test once
{
    public ExampleTests(ITestOutputHelper output) : base(output) { }

    [Fact]
    public void ValuesAreChecked() => "ready".IsEqualTo("ready");
}
```

For xUnit v3, inherit from `Softly.XUnit.V3.SoftlyXUnitTest`. Override `OnDisposeAsync()` for asynchronous cleanup instead of implementing `DisposeAsync` or `IAsyncDisposable` yourself; Softly checks assertions after the hook completes.

### Any other framework

Call `TestLogs.BeginScope(writer)` at setup and `log.ThrowIfFailed()` at teardown. The core package has no test-framework dependency. You can also fail with your own assertion when `Failed` is nonzero:

```csharp
var summary = Assertions.TakeSummary();   // resets the counts; take it once per test
Assert.AreEqual(0, summary.Failed, $"{summary.Failed} soft assertion(s) failed.");
```

## Writing assertions

- Import `Softly.Extensions` for natural extension methods. Value assertions return the original value, so expectations chain against the same actual value.
- **Pass a message to `IsEmpty` and `IsNullOrEmpty`.** `items.IsEmpty()` and `text.IsNullOrEmpty()` without arguments call older helpers that return a `bool` and check nothing. Write `items.IsEmpty("cart")`, or `items.HasCount(0)`.
- The `message` argument is optional everywhere else. When omitted it defaults to the source text of the value under test (for example `response.StatusCode`).
- Extensions delegate to the `Verify` factories, which remain available when you need an assertion object, an explicit logger or fail-hard behavior.
- Failed assertions are recorded and execution continues by default.

### Assertion catalog

The framework-independent API covers strings, objects, integer and generic numeric values, sequences, `DateTime`/`DateTimeOffset`, enums, exceptions (sync and async) and HTTP status codes. `AllSatisfy` follows standard universal-quantification semantics, so an empty sequence passes.

- **Strings, numbers, objects:** comparisons, inclusive ranges, tolerance (`IsCloseTo`), null, type and reference-identity checks.
- **JSON text:** `body.IsJsonEquivalentTo(expectedJson, ignoreMembers: ["id"])` compares content and ignores whitespace and property order.
- **HTTP status:** `IsOk`, `IsCreated`, `IsNoContent`, `IsBadRequest`, `IsUnauthorized`, `IsForbidden`, `IsNotFound`, plus class and range checks.
- **Sequences:** `HasCount`, `IsEmpty`, `ContainsValue`, `ContainsAll`, `HasNoDuplicates`, `IsInOrder`, `IsInDescendingOrder`, `AllSatisfy`, `NoneSatisfy`, and ordered or unordered equality.
- **Enums:** `DoesNotEqual`, `HasFlag`, `IsOneOf`, `IsDefined`. The fluent `IsOneOf` works for any value.
- **Dictionaries:** `HasKey`, `DoesNotHaveKey` and `HasEntry`, or `Assertions.VerifyDictionary(map)` with `ContainsKey`, `DoesNotContainKey`, `ContainsValue`, `HasValue`, `ContainsAll`, `HasCount`, `IsEmpty`, `IsNull`.
- **`Guid`, `TimeSpan`, `Uri`:** fluent checks and `Assertions.Verify(...)` overloads, including `IsCloseTo`/`IsInRange` for durations and `HasScheme`/`HasHost`/`HasPath`/`HasQueryParameter` for URLs.
- **`HttpResponseMessage`:** `HasStatus`, `IsSuccess`, `HasHeader`, `HasHeaderValue`, `HasContentType`, `ContentContainsAsync`.
- **Exceptions:** `Throws`, `ThrowsAsync`, `DoesNotThrow`, `DoesNotThrowAsync`, `ThrowsWithMessage`, `ThrowsWithMessageAsync`. Extension forms return the caught exception on success.
- **Structural comparison:** `Verify(obj).IsEquivalentTo(expected, "message", ignoreMembers: ["Id", "CreatedAt"])` ignores volatile members at any depth.

### Workflow helpers

- **Polling:** `await Assertions.EventuallyAsync(() => api.IsReady(), TimeSpan.FromSeconds(30), "service becomes ready")` retries until true or the timeout, then records one pass or fail with the attempt count.
- **Step blocks:** `Assertions.Soft(() => { ... }, "checkout step")` (and `SoftAsync`) records every failure and unexpected exception inside the block, then fails once at the end so later steps do not run on a bad state.
- **Assumptions:** `SoftlyAssume.That(condition, "reason")` in `Softly.MSTest` and `Softly.NUnit` ends the test as inconclusive instead of failed. xUnit v2 has no runtime skip, so it is not offered there.
- **Steps:** `Logging.Step("Put two chairs in the cart")` says what the test does, in the log and in the bug report. `Logging.AddReportSection("Page", () => text)` adds evidence that is only read when the test fails.
- **Failure hooks:** attach screenshots, response bodies or traces after each failed assertion. The MSTest and NUnit adapters attach files registered with `AddResultFilePath` to the test result. Exceptions from the hook are logged as warnings.

```csharp
new AssertionOptions
{
    OnFailure = failure =>
    {
        var path = Screenshot();
        failure.Log.AddResultFilePath(path);
    }
};
```

## Log output

Log files are off by default. Enable them with `SOFTLY_ENABLE_OUTPUT_LOGS=true` (or `1`) or `SoftlyLogFiles.Enabled = true`. Each test then writes one human-readable txt report to `TestResults/Softly` under the current directory, named after the test. The report contains a header with the test name and pass/fail summary, timestamped entries with levels, assertion numbers, expected/actual details and a total line.

- Set `SOFTLY_LOG_DIRECTORY` or `SoftlyLogFiles.Directory` to change the folder.
- The MSTest and NUnit adapters attach the file to the test result; upload that folder to your reporting site.
- `log.ToReport()` returns the same text in memory, and `SoftlyLogFiles.Formatter` accepts another `ILogFormatter`. Use the built-in `JsonLogFormatter` for dashboards and scripts, or write your own.
- An assertion made through an explicit `BaseLog` is recorded on that log, using its options and numbering, and is mirrored into the active test scope so it still fails the test.
- Console output uses the active `Console.Out`, so test-runner capture and redirection keep working.

### Options

Passing assertions include their number and expected/actual details by default. Configure scope defaults without affecting recorded results:

```csharp
using var scope = TestLogs.BeginScope(output,
    new AssertionOptions { LogDetailedPassingAssertions = false });
```

- `LogPassingAssertions = false` suppresses passing output entirely; pass entries and numbering are still retained.
- `IncludeSourceLocation = false` leaves the file and line out of failures.
- `FailHard` throws immediately on an assertion failure.
- `IgnoreCase` sets the default for string comparisons. An explicit `ignoreCase` argument takes precedence.
- With MSTest `SoftlyMSTest`, override `AssertionLogOptions` to apply options to every test.

An individual assertion can replace the scope defaults for that assertion only:

```csharp
42.IsGreaterThan(0, "positive", options: new AssertionOptions { LogDetailedPassingAssertions = false });
Assertions.Verify(42, options: new AssertionOptions { LogPassingAssertions = false }).Equals(42, "expected value");
```

## Protecting sensitive data in logs

Logs are designed to be pasted into bug reports, so Softly masks the values of names such as `password`, `secret`, `token`, `accessToken`, `client_secret`, `api_key` and `x-auth-token` in URL query strings, connection strings and JSON, the credentials in `Authorization` headers using `Basic`, `Bearer`, `Digest`, `Negotiate`, `Token` or `ApiKey`, cookie headers and URLs, bearer tokens, JSON web tokens and GitHub tokens, by default. Add your own rules or cap output size with `AssertionOptions`:

```csharp
new AssertionOptions
{
    Redact = text => text.Replace(accountNumber, "<account>"),
    MaxDetailLength = 4000,          // longer details are truncated
    RedactSensitiveValues = true     // default
};
```

## Support, versioning and sponsorship

- Versioning follows [SemVer](https://semver.org). Breaking changes only happen in major versions, and every build is checked against the last published packages. The wording of failure text and logs can improve in any version, so do not parse it; use `JsonLogFormatter` instead. Each release is recorded in the [changelog](https://github.com/o0lp/Softly/blob/main/changelog.md).
- The latest minor version receives fixes. Report security issues through the [security policy](https://github.com/o0lp/Softly/blob/main/SECURITY.md).
- Softly is free and MIT licensed. If your team relies on it, please consider [sponsoring the project](https://github.com/sponsors/o0lp). Company sponsors help fund maintenance, faster issue response and new adapters. One-off support is also welcome through [Buy Me a Coffee](https://buymeacoffee.com/greggismonb).
- See [CONTRIBUTING](https://github.com/o0lp/Softly/blob/main/CONTRIBUTING.md) to get involved. Third-party license information is in the [notices](https://github.com/o0lp/Softly/blob/main/THIRD-PARTY-NOTICES.md).
