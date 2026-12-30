# Troubleshooting

## A test passes although an assertion failed

Check these in order:

1. **No test log is active.** The class does not inherit from the Softly base class, or does not call the lifecycle methods. Failures then go to a log that nothing checks. Set the `SOFTLY_REQUIRE_SCOPE` environment variable to `true`, or set `TestLogs.RequireScope = true` once at assembly startup, and these assertions throw with an explanation.
2. **The call was `IsEmpty()` or `IsNullOrEmpty()` without a message.** Those overloads return a `bool` and assert nothing. See [the assertion guide](assertions.md#isempty-and-isnullorempty-need-an-argument).
3. **`TakeSummary()` was called.** It removes the assertions from the log, so your code must fail the test itself.
4. **An asynchronous assertion was not awaited.** Await `EventuallyAsync`, `ThrowsAsync`, `DoesNotThrowAsync` and `ContentContainsAsync`.

## `dotnet test` finds no tests with MSTest

`Softly.MSTest` needs MSTest 4.5.3 or later. Update `MSTest.TestAdapter` and `MSTest.TestFramework`, or the `MSTest` package.

## "The Softly test log has already been initialized"

A test class inherits from the Softly base class and also calls the lifecycle `Initialize` method. Use one of them.

## The stack trace points to `Cleanup` or `Dispose`

The test fails once, at the end, so the framework's stack trace shows the adapter. Use the line below "Checked at" in the [bug report](bug-reports.md) instead, or the `Location:` line in the log.

## A failure has no `Location:` line

The test assembly was built without debug symbols, or its PDB file is not next to it. Set `<DebugType>portable</DebugType>` in the test project. The line is also absent when `IncludeSourceLocation` is `false`.

## The location points to our own helper

Mark the helper method or class with `[StackTraceHidden]` from `System.Diagnostics`. Softly then shows its caller.

## No log files are written

They are off by default. Set `SOFTLY_ENABLE_OUTPUT_LOGS=true`. See [Logging and diagnostics](logging.md#reports-and-result-files).

## A value is shown as `***`

The text matched a secret name, such as `token=`. If the value is not secret, set `RedactSensitiveValues = false` for that assertion.
