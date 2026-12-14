# 0004: Central package management and build analyzers

**Status:** Accepted

## Context
Four projects declared their own package versions, some with floating versions (`10.0.*`, `7.*`, `5.*`), so a restore could pull
different versions on different days or machines. Build settings (target framework, nullable, implicit usings) were repeated in every project.
Two packages are pinned for security advisories and the pins were easy to lose.

## Decision
- `Directory.Packages.props` holds every version (`ManagePackageVersionsCentrally`). Project files list only package names.
  Floating versions were replaced by the versions they had resolved to.
- `Directory.Build.props` sets the shared defaults and turns on `TreatWarningsAsErrors`, `AnalysisLevel latest` and `EnforceCodeStyleInBuild`;
  `.editorconfig` holds the style and naming rules, so they fail the build, not just the IDE.
- `global.json` pins the .NET 10 SDK feature band.
- `submissions/` opts out with its own props files: the exercises are frozen evidence of past work.

## Consequences
- Upgrading a package is one edit in one file and shows up as one diff line.
- A new warning breaks the build until it is fixed or consciously suppressed.
- Anyone adding a package must add its version to `Directory.Packages.props` first (a restore error says so).
