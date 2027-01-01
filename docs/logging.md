# Logging and diagnostics

Softly keeps assertion results in a `BaseLog`. Adapters create one log for each test and route it to the framework's test output. For custom integrations, `TestLogs.BeginScope()` associates a log with the current asynchronous execution context.

## Assertion options

Set defaults on a test scope or adapter base class with `AssertionOptions`:

```csharp
using Softly.Logging;

var options = new AssertionOptions
{
    LogPassingAssertions = false,
    IgnoreCase = true,
    MaxDetailLength = 4000
};

using var scope = TestLogs.BeginScope(assertionOptions: options);
```

| Option | Effect |
|---|---|
| `LogPassingAssertions` | Suppresses passing assertion output when false; results remain recorded. |
| `LogDetailedPassingAssertions` | Includes expected/actual details in passing output. |
| `FailHard` | Throws immediately for a failed assertion instead of only recording it. |
| `IgnoreCase` | Default case behavior for string assertions; per-call settings take precedence. |
| `RedactSensitiveValues` | Enables built-in masking of common sensitive keys; enabled by default. |
| `IncludeSourceLocation` | Adds the test file and line to failures; enabled by default. |
| `Redact` | Custom text transformation for organization-specific data. |
| `OnFailure` | Callback after a failure is recorded, useful for attaching evidence. |
| `MaxDetailLength` | Maximum length for individual assertion message, detail, and failure-reason text; `null` means unlimited. |

Options supplied to an individual assertion override the log defaults for that assertion.

## Source locations

A failure shows the first caller outside Softly that has debug symbols, such as `Location: /src/OrderTests.cs:line 21`. No location appears when the test assembly has no PDB file. To show the test instead of your own assertion helper, mark the helper with `[StackTraceHidden]`.

The stack is only read when an assertion fails, except for asynchronous assertions such as `EventuallyAsync`, which read it before they start waiting.

## Reports and result files

Text log files are disabled by default. Enable them with `SOFTLY_ENABLE_OUTPUT_LOGS=true` (or `1`) or set `SoftlyLogFiles.Enabled = true`. Files are written under `TestResults/Softly` by default.

| Setting | Purpose |
|---|---|
| `SOFTLY_ENABLE_OUTPUT_LOGS` / `SoftlyLogFiles.Enabled` | Enable or disable report files. An explicit property value takes precedence over the environment variable. |
| `SOFTLY_LOG_DIRECTORY` / `SoftlyLogFiles.Directory` | Select the report directory. |
| `SoftlyLogFiles.Formatter` | Replace the default text formatter with `JsonLogFormatter` or your own `ILogFormatter`. |
| `BaseLog.ToReport()` | Format a report in memory without writing a file. |

MSTest and NUnit adapters attach enabled report files to the test result. xUnit adapters write the report path to test output; configure your runner or reporting pipeline to collect that file if needed.

`OnFailure` receives an `AssertionFailure` after the failure is recorded. Use `failure.Log.AddResultFilePath(path)` to register evidence with the log. The MSTest and NUnit adapters attach registered files that exist to the test result. xUnit has no attachment support in these adapters; a custom integration can read the paths with `GetResultFilePaths()`. If the callback throws, Softly records a warning rather than replacing the assertion result.

Evidence files can contain secrets. Softly's log redaction does not inspect or redact their contents; sanitize them before attaching or sharing them.

## Sensitive data

Built-in redaction masks the values of `password`, `passwd`, `pwd`, `pw`, `client_secret`, `secret`, `token`, `access_token`, `refresh_token`, `id_token`, `api_key`, `x-api-key` and `x-auth-token`, also written in camelCase or with hyphens. It covers URL query parameters, connection strings, and JSON properties, including JSON nested in a string. It also masks credentials after `Authorization:` schemes `Basic`, `Bearer`, `Digest`, `Negotiate`, `Token` and `ApiKey`, in cookie and API key headers and in URLs, bearer tokens, JSON web tokens and GitHub tokens. When a cookie or API key header stands in quotes up to the end of a line, as in a `curl` command, the closing quote and the backslash after it stay, so that the command still works in a terminal. It is a safety net, not a general-purpose data-loss-prevention system: custom formats, encoded keys, and organization-specific identifiers may need a custom `Redact` callback.

Assertion messages and expected/actual details can contain application data. Do not include secrets in test names or assertion messages. Arbitrary text written directly through `BaseLog.Write`, `WriteLine`, `Info`, or similar methods is not an assertion value and should be sanitized by the caller before writing.

The custom redactor runs on assertion text before it is stored or written. Keep it deterministic, avoid throwing, and test it with representative sensitive values. `MaxDetailLength` limits assertion text fields, not the total size of an entire test report or arbitrary log output.

## Counts and finalization

`BaseLog.ThrowIfFailed()` throws `SoftlyException` containing recorded failures. With a `BugReportInfo`, its message is a [bug report](bug-reports.md). Framework adapters call it during cleanup. `Assertions.TakeSummary()` returns counts and removes assertion entries from the log; only use it when the test integration takes responsibility for failing on the returned `Failed` count.
