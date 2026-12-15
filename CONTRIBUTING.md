# Contributing

Thanks for helping. Bug reports, fixes and new features are welcome.

## Before you start

- For anything larger than a small fix, open an issue first so the approach can be agreed before you write the code.
- Reference the clause of ASHRAE 135 that your change implements or fixes. Please do not paste text from the standard into the repository; it is copyrighted by ASHRAE.

## Development

You need the .NET 11 SDK (see `global.json`) and the .NET 8 and .NET 10 runtimes.

```
dotnet build
dotnet test
```

Tests run on net8.0, net10.0 and net11.0. A change should pass on all three, and on Windows and Linux (CI checks both).

Guidelines:

- Add or update tests for every behaviour change, including a test that fails without the fix.
- Public types and members need XML doc comments.
- Keep the existing style; `src/Bacnet.Client/.editorconfig` has the formatting rules.
- Treat anything decoded from the network as untrusted: malformed input must fail cleanly, never crash or hang.

## Pull requests

- Keep each pull request to one topic.
- Describe what changed and why, and note any breaking change to the public API.
- CI must pass before merging.

## Releasing

Maintainers only. Releases are automated by `.github/workflows/release.yml`.

1. Make sure `main` is green in CI.
2. Pick the version using [Semantic Versioning](https://semver.org/). While at 0.x, bump the minor version for breaking changes.
3. Tag and push:

   ```
   git tag v0.2.0
   git push origin v0.2.0
   ```

   Use a suffix for a pre-release, e.g. `v0.2.0-preview.1`.

4. The workflow runs the tests on Windows and Linux, packs all packages with the tag's version, pushes them to nuget.org and creates a GitHub release with generated notes. Edit the release notes on GitHub afterwards if needed.

A pushed version cannot be replaced on nuget.org. If a release is broken, unlist it on nuget.org and release a new patch version.
