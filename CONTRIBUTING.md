# Contributing to Softly

Thanks for helping improve Softly.

Planned work is in the [backlog](docs/BACKLOG.md). Add new work there before you build it.

## Getting started
1. Install the .NET 11 SDK (it builds net8.0, net9.0, net10.0 and net11.0; install the matching runtimes to run all tests).
2. `dotnet build Softly.slnx -c Release` — must finish with **zero warnings** (warnings are errors).
3. `dotnet test Softly.slnx -c Release` — must pass and keep **line coverage above the 91% gate**.

CI also packs the five packages into a local feed and runs `tests/PackageConsumer` against the installed packages on .NET 8 and, on Windows, a .NET Framework 4.8-targeted executable on the runner's installed runtime. The smoke consumer checks assertion aggregation and the adapter cleanup paths; it is not a substitute for running tests inside every supported test runner.

## Compatibility
Consumers must be able to update without changing code.
- Do not remove or change public members, and do not add members to public interfaces. Add extension methods instead.
- Do not add optional parameters to existing methods; that breaks compiled consumers.
- Check that a new fluent overload does not make an existing call ambiguous or change which method it picks.
- `dotnet pack` compares the packages with `PackageValidationBaselineVersion`, the last published version.

## Other languages
Softly for Python is in [`python/`](python), for TypeScript in [`typescript/`](typescript), and for Java in [`java/`](java). The cases in [`spec/`](spec) keep all languages the same: `SharedSpecTests` runs them here, and `EveryFluentCheckIsListed` fails when you add a fluent check without saying what the other languages do. [spec/README.md](spec/README.md) explains how.

## Pull requests
- Branch from `main` and keep each PR focused.
- Add focused tests for new and changed behaviour (assertion semantics, including empty/unequal collections, string comparison direction/case/null behaviour, and structural equality).
- `src/Softly` must stay test-framework independent; framework code belongs in the adapter packages.
- Update the README and `changelog.md` when public APIs or package boundaries change.
- CI (build, tests, coverage, pack, dependency audit, CodeQL) must be green before merge.

## Releasing (maintainers)
1. Set `<Version>` in `Directory.Build.props`, and put the version and date in `changelog.md`.
2. Merge to `main`, then push a tag `vX.Y.Z` matching that version.
3. The workflow tests, packs, uses the finished packages in `tests/PackageConsumer`, and stops when a dependency of a package is vulnerable or deprecated. Approve the `nuget` environment deployment; the workflow then publishes the packages, attests provenance and attaches SBOMs to the GitHub release.
4. When the packages are on nuget.org, set `PackageValidationBaselineVersion` to that version.
5. Update the website for the new version, as described in [Keep the sites in step](https://github.com/o0lp/o0lp-site/blob/main/docs/keeping-in-step.md).

The Python package has its own version in `python/pyproject.toml`. A tag `python-vX.Y.Z` that matches it starts `python-publish.yml`, which tests the built package and publishes it to PyPI through a trusted publisher and the `pypi` environment.

The TypeScript package has its own version in `typescript/package.json`. A tag `typescript-vX.Y.Z` that matches it starts `typescript-publish.yml`, which tests the packed package and publishes it to npm as `@o0lp/softly` through a trusted publisher and the `npm` environment.

The Java package has its own version in `java/pom.xml`. A tag `java-vX.Y.Z` that matches it starts `java-publish.yml`, which tests the finished package, signs it and sends it to Maven Central as `com.o0lp:softly` through the `maven-central` environment. Somebody then publishes it at <https://central.sonatype.com/publishing/deployments>.

## Conduct
Participation is governed by the [Code of Conduct](CODE_OF_CONDUCT.md).
