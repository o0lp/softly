# Bug reports from failed tests

When a test fails, its failure message is a finished bug report. Copy it from the build output and paste it into GitHub, Azure DevOps, Jira or any other tracker. Nothing has to be cleaned up first.

This needs version 1.2.0 or later.

## What it looks like

```text
2 soft assertion(s) failed.

===== BUG REPORT: copy everything below this line =====

# CartTests.AddsTax: order total (expected 108.00, but was 100.00) and 1 more

- **Test:** `Shop.CartTests.AddsTax`
- **Failed:** 2026-12-30 01:00:03 UTC

## Steps to reproduce

1. Sign in as a customer
2. Open https://shop.example/cart?token=***
3. To do all of this automatically, run the test: `dotnet test --filter "FullyQualifiedName=Shop.CartTests.AddsTax"`

## Failure 1 of 2: order total

**Expected:** `108.00`

**Actual:** `100.00`

Checked at [`tests/CartTests.cs:12`](https://github.com/acme/shop/blob/0123456/tests/CartTests.cs#L12).

## Failure 2 of 2: currency

**Expected:** `EUR`

**Actual:** `USD`

Checked at [`tests/CartTests.cs:13`](https://github.com/acme/shop/blob/0123456/tests/CartTests.cs#L13).

## Environment

- **Repository:** acme/shop
- **Branch:** main
- **Commit:** 0123456
- **Build:** https://github.com/acme/shop/actions/runs/42 (GitHub Actions)
- **System:** Ubuntu 24.04.5 LTS, X64
- **Runtime:** .NET 10.0.16
- **Culture:** en-US, time zone Etc/UTC

===== END OF BUG REPORT =====
```

The report is Markdown, and it also reads well where Markdown is not supported. The first line is a good title for the work item.

You get it by inheriting the Softly base class of your test framework, or by calling its lifecycle methods. The live log of every check is still in the test output.

## Say what the test does

A report is most useful when somebody else can follow it. Describe the steps in the test:

```csharp
Logging.Step("Sign in as a customer");
Logging.Step("Put two chairs in the cart");
cart.Total.IsEqualTo(108.00m, "order total");
```

`Logging` is a property of the base classes. Anywhere else, use `TestLogs.Log.Step(...)`. The steps are also in the log, as `[STEP 1]` and so on. The same step several times in a row becomes one line with a count.

Give assertions a message, such as `"order total"`. It becomes the title. Without one, Softly uses the source expression.

## Add evidence

`AddReportSection` adds a part of your own. Its text is only read when the test fails:

```csharp
Logging.AddReportSection("Last response", () => lastResponseBody);
```

Files registered with `Logging.AddResultFilePath(path)` are listed by name. The MSTest and NUnit adapters attach them to the test result.

## Name the tested system

Call this once before the tests run, for example in the assembly setup:

```csharp
BugReport.SetEnvironment("Site", "https://staging.shop.example");
BugReport.SetEnvironment("Shop version", version);
```

Softly adds the repository, branch, commit and a link to the build on GitHub Actions, Azure Pipelines, GitLab CI and Jenkins. On GitHub and GitLab, the failed line is a link to the source. It never adds the name of the computer or the user, and it shortens paths so that they start in the repository.

## A copy button on GitHub

Point `SOFTLY_BUG_REPORT_FILE` to a file, and every report is also added there, in a code block. GitHub shows a copy button on each one in the job summary:

```yaml
- run: SOFTLY_BUG_REPORT_FILE="$GITHUB_STEP_SUMMARY" dotnet test
  shell: bash
```

On Azure Pipelines, write to a file and upload it as a summary:

```yaml
- script: dotnet test
  env:
    SOFTLY_BUG_REPORT_FILE: $(Agent.TempDirectory)/bugs.md
- script: |
    if [ -f "$(Agent.TempDirectory)/bugs.md" ]; then echo "##vso[task.uploadsummary]$(Agent.TempDirectory)/bugs.md"; fi
  condition: always()
```

## Exceptions and other assertions

A test can also fail by an exception or by an assertion of the test framework. That message comes from the framework, so the bug report is in the test output below it. It has the same parts, with the error, the line that threw it and a stack trace without the calls of the framework.

This works with MSTest, NUnit and xUnit v3. xUnit v2 does not tell a test how it ended, so there it only works for Softly assertions.

## Secrets

Reports are made to be shared, so everything in them is masked as described in [Sensitive data](logging.md#sensitive-data), including your `Redact` callback. Masking is a safety net and can't know every secret. An exception message that the test framework prints itself is not masked.

## Turn it off

Set the environment variable `SOFTLY_BUG_REPORTS=false`, or `BugReport.Enabled = false` once at startup. The failure message is then the short list of failures, as in version 1.1.

## Your own test framework integration

`ThrowIfFailed()` keeps the short list. Pass what you know about the test to get a report:

```csharp
scope.Log.ThrowIfFailed(new BugReportInfo
{
    TestName = "Shop.CartTests.AddsTax",
    TestCommand = "dotnet test --filter \"FullyQualifiedName=Shop.CartTests.AddsTax\""
});
```

For a test that an exception stopped, set `ErrorMessage` and `ErrorStackTrace`, and call `scope.Log.WriteBugReport(info)`. `BugReport.Create(log, info)` returns the Markdown without the lines that mark its start and end. Setting `SOFTLY_BUG_REPORTS=true` turns on reports for `ThrowIfFailed()` too.
