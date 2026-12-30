# Backlog

Work on Softly that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://softly.o0lp.com> and the README links to the site; both are in the next release, because nuget.org cannot change a published version.
- [ ] **Say which MSTest version is needed (Docs).** With MSTest older than 4.5.3, `dotnet test` finds no tests in a project that uses `Softly.MSTest`. The website says so, and this repository doesn't. Acceptance criteria: the README and the getting started, adapter and troubleshooting guides name the version and what goes wrong with an older one.
- [ ] **Check the finished packages in a release (Release).** Built on 2026-12-28: the release uses its own packages in `tests/PackageConsumer` and audits their dependencies before anybody approves it. Acceptance criteria: both steps passed in the next release.

## Other languages

Asked for by the owner on 2026-12-30: the packages for the most used testing languages, kept in sync.

- [ ] **Softly for Python (Python).** Built on 2026-12-30: the checks, the masking, the report and a pytest plugin. Acceptance criteria: it passes every case in `spec/` on Python 3.11 to 3.15; the report matches the one of C#; `pip install softly` works from PyPI; the website has its guides.
- [ ] **The rest of the C# checks in Python (Python).** `notYet` in `spec/checks.json` has the list: headers and parts of an address, exact exceptions, blank texts and a few classes of HTTP status. Also open: report files, and a base class for `unittest` without pytest. Acceptance criteria: `notYet` is empty, or each check that is left has a reason in `instead`.
- [ ] **Softly for TypeScript and JavaScript (TypeScript).** On npm as `@o0lp/softly`, the owner's choice on 2026-12-30. Acceptance criteria: it passes every case in `spec/`, with Playwright Test, Vitest and Jest.
- [ ] **Softly for Java (Java).** Acceptance criteria: it passes every case in `spec/`, with JUnit and TestNG.

## Suggested order

1. **The MSTest version,** because a new user can lose time on it.
2. **The website links,** together with the next release, which also shows that the new checks of the packages work.
3. **Python, then TypeScript, then Java.** Python is asked for most in test jobs, and its package is the furthest.
