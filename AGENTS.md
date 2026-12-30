# Agent instructions

Read [.github/copilot-instructions.md](.github/copilot-instructions.md) before changing anything. It is the full set of rules for every coding agent. The ones most often missed:

- **Never break consumers.** No removed or changed public members, no new interface members, and no new optional parameters on existing methods. `dotnet pack Softly.slnx -c Release` checks the packages against the last published version.
- **Fail softly.** An assertion records its failure and the test continues.
- **Keep `src/Softly` free of test frameworks** and third-party runtime dependencies.
- **A failure is a finished bug report.** `BugReport` makes it, and people paste it without editing. See [docs/bug-reports.md](docs/bug-reports.md).
- **Never log secrets.** Assertion text goes through `LogSanitizer`.
- **Update the documentation in the same pull request:** README, `docs/`, `changelog.md` and these instructions.

## Commands

```sh
dotnet format Softly.slnx --verify-no-changes
dotnet build Softly.slnx -c Release      # zero warnings
dotnet test Softly.slnx -c Release       # needs the .NET 8, 9, 10 and 11 runtimes
dotnet pack Softly.slnx -c Release -o artifacts
```

After a change in `python/` or `spec/`, in the `python` folder:

```sh
pip install -e . --group dev
ruff format --check && ruff check && mypy && pytest
```

After a change in `typescript/` or `spec/`, in the `typescript` folder:

```sh
npm ci
npm run check && npm test
```

After a change in `java/` or `spec/`, in the `java` folder. `mvn spotless:apply` formats the code:

```sh
mvn spotless:check verify
```

## Layout

| Path | Contents |
|---|---|
| `src/Softly` | Core package: assertions, fluent extensions, logging |
| `src/Softly.MSTest`, `src/Softly.NUnit`, `src/Softly.XUnit`, `src/Softly.XUnit.V3` | Framework adapters |
| `src/*.Tests`, `src/Softly.TestCases` | Tests, and the scenario catalog the suites share |
| `tests/PackageConsumer` | Smoke test that installs the packed packages |
| `docs` | User guides |
| `python` | Softly for Python, with its own version and README. On PyPI as `softly`. |
| `typescript` | Softly for TypeScript and JavaScript, with its own version and README. On npm as `@o0lp/softly`. The files `src/vitest.ts`, `jest.ts`, `node.ts` and `playwright.ts` are the setups of the test runners. |
| `java` | Softly for Java, with its own version and README. On Maven Central as `com.o0lp:softly`. The packages `junit` and `testng` in it are the setups of the test frameworks. The tests in `examples` fail on purpose. |
| `spec` | The checks and cases that every language must pass |

## Keeping the languages in sync

Softly exists for C#, Python, TypeScript and Java. A user must get the same checks, the same results, the same masking of secrets and the same report in each. Read [spec/README.md](spec/README.md) before you change behavior in any of them.

1. **Start in `spec/`.** Add the case for a new check, a changed rule or a bug there first. The tests of every language read it, so they fail until each language does it.
2. **Change every language in the same pull request.** If one has to wait, put the check in its `notYet` in `spec/checks.json` and add a backlog item. Never leave it out silently.
3. **A bug in one language is a question for all.** Check the others with the same case, and say in the pull request what you found.
4. **Follow each language where it differs:** names such as `is_equal_to` in Python and `isEqualTo` in TypeScript and Java, how a value looks, and how a test framework is used. The meaning of a check never differs.
5. **Never delete or weaken a case** to get a language to pass.
6. **Documentation too.** Update the README and examples of each language that you changed. In the pull request, list each language with "changed", "nothing needed" or "waits, see backlog".
7. **A new language** gets its own folder, a runner for all of `spec/`, its part of `spec/checks.json`, a workflow that also runs when `spec/` changes, and a line in this file.

## Backlog

Planned work is in [docs/BACKLOG.md](docs/BACKLOG.md), in the format of the [backlog standard](https://github.com/o0lp/o0lp-site/blob/main/docs/backlog-standard.md).

- When asked what to do next, use its suggested order. A direct request from the owner comes first.
- When asked for new work, look for it there first. If an item covers it, tell the owner which one. If not, add it with acceptance criteria before you build it.
- Update the item in the same pull request. Tick it only when its acceptance criteria were checked, not when the code is written. Add follow-up work that you find but don't do.

## Website

Softly has a website and a tile on o0lp.com, both in [o0lp/o0lp-site](https://github.com/o0lp/o0lp-site).
They describe the latest release.

- When you prepare a release, also open a pull request there with the new version, guides and
  examples. Follow [its guide](https://github.com/o0lp/o0lp-site/blob/main/docs/keeping-in-step.md).
  Merge it when the packages are on nuget.org.
- When another change makes something on the site wrong, fix it there the same way.
- **Keep the languages in sync.** The step-by-step guides at https://softly.o0lp.com/docs are written in
  [packages/guides/softly](https://github.com/o0lp/o0lp-site/tree/main/packages/guides/softly) there. They show
  each example in every programming language that the package can be installed in, and a dropdown switches
  between them. A new or changed feature is a change to the package, the guides and the examples of all
  those languages. If one can't have it, say so in the guide. Follow
  [its rules](https://github.com/o0lp/o0lp-site/blob/main/packages/README.md#keep-the-languages-in-sync).
- In every pull request here, review those guides for what you changed. Say which ones you reviewed, what the
  website needs, or that it needs nothing.
