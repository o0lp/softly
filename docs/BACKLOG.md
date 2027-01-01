# Backlog

Work on Softly that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Failure output

- [ ] **Failures that can be pasted into a bug (Output).** Asked for by the owner on 2026-12-30: the output of a build should be the best there is, and fit in a work item without editing. Built for 1.2.0. Acceptance criteria: with MSTest, NUnit, xUnit v2 and xUnit v3, the message of a failed test holds the title, steps, expected and actual results, line, commit, build and environment, without a secret (checked on 2026-12-30 with a sample project for each); GitHub shows a copy button in a real job summary (not checked yet); 1.2.0 is on nuget.org (checked on 2026-12-30).
- [ ] **A bug report when an own cleanup fails in MSTest (C#).** MSTest leaves out the cleanup of the base class when a `[TestCleanup]` of the test class throws an error, so the failed checks are only in the output of the test, without the bug report. Found on 2026-12-30 with 1.2.0. NUnit, pytest, Vitest, Jest and node:test were checked, and have the report. Acceptance criteria: the failure of such a test has its report; a test fails without the change.
- [ ] **Secrets in Python dataclasses (Python).** Found on 2027-01-01: `Session(passwords=['...'])` and `{'token': UUID('...')}` reached the report unmasked in Python 0.1.0. Fixed with tests. Acceptance criteria: a Python version with the fix is on PyPI.
- [ ] **More kinds of authorization (All languages).** Found on 2027-01-01: in plain text, `Authorization: Token abc123` and `x-auth-token: abc123` reached the report unmasked, because only the Basic, Bearer, Digest and Negotiate schemes and the cookie and API key headers were known. Implemented the redaction and shared cases in C#, Python, TypeScript and Java on 2027-01-01. Acceptance criteria: `spec/redaction.json` has cases for the `Token` and `ApiKey` schemes and for `X-Auth-Token`, and every language passes them without masking ordinary sentences. C#, Python and TypeScript pass; Java could not be run because this environment has no JDK or Maven.
- [ ] **Commands that can be pasted (All languages).** Found on 2026-12-31: a cookie or API key header in a `curl` command lost its closing quote and the backslash when it was masked. Fixed in C#, Python, TypeScript and Java, with cases in `exact` of `spec/redaction.json`. Acceptance criteria: the command runs in a shell with the masked values (checked on 2026-12-31 with Fetchly for Python); the fix is released for each language: NuGet 1.2.2, and the next versions on PyPI, npm and Maven Central.

## Packages and documentation

- [ ] **Link the packages to the website (Packaging).** Built for 1.2.0. The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://softly.o0lp.com> and the README links to the site; both are in the next release, because nuget.org cannot change a published version.
- [x] **Say which MSTest version is needed (Docs).** Done on 2026-12-30: the README and the getting started, adapter and troubleshooting guides say that `Softly.MSTest` needs MSTest 4.5.3, and that `dotnet test` finds no tests with an older one.
- [ ] **Check the finished packages in a release (Release).** Built on 2026-12-28: the release uses its own packages in `tests/PackageConsumer` and audits their dependencies before anybody approves it. Acceptance criteria: both steps passed in the next release.

## Other languages

Asked for by the owner on 2026-12-30: the packages for the most used testing languages, kept in sync.

- [x] **Softly for Python (Python).** Version 0.1.0 is on PyPI since 2026-12-30. Installed from there, all its tests pass. The shared cases pass on Python 3.11 to 3.15, and the website has its guides.
- [ ] **The rest of the C# checks in Python (Python).** `notYet` in `spec/checks.json` has the list: headers and parts of an address, exact exceptions, blank texts and a few classes of HTTP status. Also open: report files, and a base class for `unittest` without pytest. Acceptance criteria: `notYet` is empty, or each check that is left has a reason in `instead`.
- [x] **Softly for TypeScript and JavaScript (TypeScript).** Version 0.1.0 is on npm as `@o0lp/softly` since 2026-12-30. Installed from there, the examples of the website pass. The shared cases pass on Node.js 22 to 26 and on Windows, and the website has its guides.
- [ ] **The rest of the C# checks in TypeScript (TypeScript).** `notYet` in `spec/checks.json` has the list, which is the one of Python. Also open: a setup for Mocha, where a hook that throws ends the whole suite, and the error of the test in the report of Jest. Acceptance criteria: as for Python, and each open setup works or the README says why not.
- [ ] **Softly for Java (Java).** On Maven Central as `com.o0lp:softly`. Built on 2026-12-30 in `java/`, with setups for JUnit and TestNG. Acceptance criteria: it passes every case in `spec/` on Java 17, 21 and 25 and on Windows; a failed test of each framework has a report; a project gets it from Maven Central; the website has its guides.
- [ ] **The rest of the C# checks in Java (Java).** `notYet` in `spec/checks.json` has the list, which is the one of Python. Acceptance criteria: as for Python.
- [ ] **Own checks that point at the test (TypeScript, Java).** In C#, `[StackTraceHidden]` and in Python, `__tracebackhide__` keep a method with checks of your own out of the report, so that it points at the line in the test. TypeScript and Java have no way to say this yet. Acceptance criteria: each has one, with a test, and the guide about own checks on softly.o0lp.com shows it.

## Suggested order

1. **Release 1.2.3,** which keeps the commands in a bug report whole and masks additional authorization secrets.
2. **Python, then TypeScript, then Java.** Python is asked for most in test jobs, and its package is the furthest.
