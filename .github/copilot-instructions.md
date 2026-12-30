# Copilot Instructions

## Build, format and test (run before completing any change)
1. `dotnet format Softly.slnx` to apply `.editorconfig` whitespace, style and analyzer fixes. Review the diff afterwards; revert and hand-fix any file it mangles.
2. `dotnet format Softly.slnx --verify-no-changes` must report nothing.
3. `dotnet build Softly.slnx -c Release` must finish with 0 warnings and 0 errors (`TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are on).
4. `dotnet test Softly.slnx -c Release` must pass on net8.0, net9.0, net10.0 and net11.0 with coverage above the 91% threshold in `Softly.Tests.csproj`. Use the coverage report; do not estimate it.

## Other languages
- Softly also exists for Python, TypeScript and Java. A new or changed check, rule or bug fix starts with a case in `spec/` and is made in every language in the same pull request. Follow "Keeping the languages in sync" in `AGENTS.md`.

## Coding style and diagnostics
- Follow the root `.editorconfig` (LF endings, UTF-8 without BOM, file-scoped namespaces, braces always, explicit accessibility). Do not bypass diagnostics just to pass the build.
- Resolve every warning in affected projects. Do not suppress, downgrade or ignore warnings unless the suppression is narrowly justified, documented and approved. The only relaxed rules are the test-project section of `.editorconfig` (`src/*.Tests/**.cs`).
- Prefer project-wide imports in the existing `Usings.cs` global usings file; keep file-specific imports local.
- Build multiline messages with `StringBuilder.AppendLine()`, not `Environment.NewLine` concatenation.
- Use `CultureInfo.InvariantCulture` for formatting numbers and interpolated strings appended to a `StringBuilder` (CA1305), so logs are identical on every machine.
- Validate public-method reference parameters with `ArgumentNullException.ThrowIfNull` (CA1062).
- Use `System.Text.Json` only; do not reintroduce Newtonsoft.Json or other third-party runtime dependencies in `src/Softly`.

## Architecture
- Keep `src/Softly` framework-independent; test-framework dependencies belong in the adapter packages (`Softly.MSTest`, `Softly.NUnit`, `Softly.XUnit`, `Softly.XUnit.V3`).
- Assertions must fail softly (record and continue). Failure output must stay copy-paste friendly for bug reports, and assertion names should read fluently.
- Logged values pass through `LogSanitizer` redaction and truncation. When redacting URL query parameters, handle `password`, `client_secret` and `pw`. Never log secrets unredacted.

## Compatibility
- Never break consumers: do not remove, rename or change the signature of a public member, and do not add members to public interfaces (`IAssertions*`, `ILogFormatter`). Expose new checks as extension methods.
- Do not add optional parameters to existing public methods; compiled consumers would fail with `MissingMethodException`. Add an overload, or an `AssertionOptions` property.
- Before adding a fluent overload, check that existing calls still compile and bind to the same method, including calls that pass `null` or only a message.
- `IsEmpty()` and `IsNullOrEmpty()` without arguments bind to legacy `bool` helpers and assert nothing. Do not use them in tests or examples; pass a message.
- `PackageValidationBaselineVersion` must be the last published version. Do not lower it or add suppressions to pass validation.

## Diagnostics
- Format values with `ValueFormatter`, not string interpolation, so text does not depend on the culture and dates keep fractional seconds.
- Failures carry the caller's file and line through `SourceLocator`. Synchronous assertions need no extra code. Asynchronous ones must call `SourceLocator.CaptureCaller` before the first `await`.
- Keep `Message:` as the last line of a formatted failure in the log.
- The message of a failed test is a bug report (`BugReport`) that people paste into a tracker as it is. Everything in it goes through `LogSanitizer`, and it never has the name of a computer or a user, or a path above the repository. Keep its start and end lines: Softly.Automation finds the report by them.
- Record a problem with the actual value as a soft failure. Throw only when the caller passed an invalid argument.
- Adapter writers must forward `Write` as well as `WriteLine`; `BaseLog.Info` uses both.

## Testing
- Give each test its own `BaseLog` and call `ThrowIfFailed()` (or the framework adapter's teardown) so accumulated failures fail the test.
- Add focused tests for new and changed behavior, including regression tests for assertion semantics: empty and unequal collection dimensions, string comparison direction/case/null behavior, and structural object equality.
- Fix coverage regressions; never weaken the threshold or exclude production code.

## Packaging and docs
- Document a new assertion in the README catalog and `docs/assertions.md`, and a new option in `docs/logging.md`. README links must be absolute because nuget.org shows the README.
- When a convention changes, update this file and `AGENTS.md` in the same pull request.
- For every pull request, audit all documentation files and modify documentation where it is inaccurate or incomplete for the PR's changes.
- Keep NuGet metadata, `README.md` (usage workflow) and `changelog.md` accurate when changing public APIs or package boundaries.
- Any change to shipped `src/Softly*` package code (including bug fixes) needs a `changelog.md` entry and a `<Version>` bump in `Directory.Build.props` (SemVer: patch for fixes, minor for features); the publish workflow requires tag `vX.Y.Z` to match it. Skip both for CI, docs, test-only and other non-shipping changes.

## Documentation audit for pull requests

Before creating or finalizing every pull request:

- Audit the repository's documentation, including the README and any docs directory, against the current implementation and the changes in the PR.
- Update documentation affected by the PR, and correct other stale or inaccurate documentation when appropriate. Report unrelated issues that are outside the PR's scope.
- In the PR description, summarize the documentation audit and updates. If no updates are needed, explain why; disclose anything that could not be verified.
