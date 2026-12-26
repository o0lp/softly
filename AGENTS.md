# Agent instructions

Read [.github/copilot-instructions.md](.github/copilot-instructions.md) before changing anything. It is the full set of rules for every coding agent. The ones most often missed:

- **Never break consumers.** No removed or changed public members, no new interface members, and no new optional parameters on existing methods. `dotnet pack Softly.slnx -c Release` checks the packages against the last published version.
- **Fail softly.** An assertion records its failure and the test continues.
- **Keep `src/Softly` free of test frameworks** and third-party runtime dependencies.
- **Never log secrets.** Assertion text goes through `LogSanitizer`.
- **Update the documentation in the same pull request:** README, `docs/`, `changelog.md` and these instructions.

## Commands

```sh
dotnet format Softly.slnx --verify-no-changes
dotnet build Softly.slnx -c Release      # zero warnings
dotnet test Softly.slnx -c Release       # needs the .NET 8, 9, 10 and 11 runtimes
dotnet pack Softly.slnx -c Release -o artifacts
```

## Layout

| Path | Contents |
|---|---|
| `src/Softly` | Core package: assertions, fluent extensions, logging |
| `src/Softly.MSTest`, `src/Softly.NUnit`, `src/Softly.XUnit`, `src/Softly.XUnit.V3` | Framework adapters |
| `src/*.Tests`, `src/Softly.TestCases` | Tests, and the scenario catalog the suites share |
| `tests/PackageConsumer` | Smoke test that installs the packed packages |
| `docs` | User guides |
