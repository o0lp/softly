# Backlog

Work on Softly that is planned or unfinished. Being on the list is no promise: the owner picks what is built.
Items follow the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

## Packages and documentation

- [ ] **Link the packages to the website (Packaging).** The project address on nuget.org still goes to GitHub. Acceptance criteria: `PackageProjectUrl` is <https://softly.o0lp.com> and the README links to the site; both are in the next release, because nuget.org cannot change a published version.
- [ ] **Say which MSTest version is needed (Docs).** With MSTest older than 4.5.3, `dotnet test` finds no tests in a project that uses `Softly.MSTest`. The website says so, and this repository doesn't. Acceptance criteria: the README and the getting started, adapter and troubleshooting guides name the version and what goes wrong with an older one.
- [ ] **Check the finished packages in a release (Release).** Built on 2026-12-28: the release uses its own packages in `tests/PackageConsumer` and audits their dependencies before anybody approves it. Acceptance criteria: both steps passed in the next release.

## Suggested order

1. **The MSTest version,** because a new user can lose time on it.
2. **The website links,** together with the next release, which also shows that the new checks of the packages work.
