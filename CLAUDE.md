# CLAUDE.md

This file provides guidance to Claude Code when working with the KtsuBuild project.

## Project Overview

KtsuBuild is a **.NET build automation CLI tool** that replaces the legacy PSBuild PowerShell module. It provides semantic versioning, metadata generation, and multi-platform publishing for the ktsu.dev ecosystem of 79+ .NET projects.

## Solution Structure

```
KtsuBuild.sln
├── .serena/             # Serena MCP plugin configuration
│   ├── project.yml      # C# language server and project settings
│   └── .gitignore       # Ignores cache directory
├── KtsuBuild/           # Core library (multi-targeted)
├── KtsuBuild.Tool/      # CLI, packed as a .NET tool (net10.0)
└── KtsuBuild.Tests/     # Test project (net9.0, MSTest.Sdk)
```

### KtsuBuild (Core Library)

Multi-targeted: net10.0, net9.0, net8.0, net7.0, net6.0, net5.0, netstandard2.0, netstandard2.1

| Namespace | Purpose |
|-----------|---------|
| `KtsuBuild.Abstractions` | 10 interfaces defining all service contracts |
| `KtsuBuild.Configuration` | Build configuration from environment/options |
| `KtsuBuild.DotNet` | .NET SDK operations (restore, build, test, pack, publish) |
| `KtsuBuild.Git` | Git operations, version calculation, commit analysis |
| `KtsuBuild.Metadata` | Metadata generation (VERSION, CHANGELOG, LICENSE, AUTHORS) |
| `KtsuBuild.Publishing` | NuGet publishing, GitHub releases |
| `KtsuBuild.Utilities` | Process runner, logger, environment setup |

### KtsuBuild.Tool (CLI)

Uses `System.CommandLine` 2.0.3 with DI via `Microsoft.Extensions.DependencyInjection`.

Built with `ktsu.Sdk.Tool`, so it packs as `ktsu.KtsuBuild.Tool` and installs as the `ktsubuild`
command. The command name is derived from the solution name by the SDK.

### KtsuBuild.Tests

Uses MSTest.Sdk with Microsoft.Testing.Platform runner and NSubstitute for mocking.

## Build and Test Commands

```bash
# Build
dotnet build

# Run tests (357 tests)
dotnet test

# Run CLI directly
dotnet run --project KtsuBuild.Tool -- <command> [options]

# Example: dry-run CI against another project
dotnet run --project KtsuBuild.Tool -- ci --workspace /path/to/project --dry-run
```

### Reproducing SonarCloud warnings locally

CI analyses this repository with the SonarCloud scanner, which injects the Sonar
analyzers into the compilation. A plain `dotnet build` does **not** run them, so Sonar
warnings are invisible locally and only surface after a push. To run the same analyzers
with the same rule set:

```bash
dotnet build -p:CustomBeforeMicrosoftCommonProps=$PWD/.sonarlint/sonar-local.props
```

```powershell
dotnet build -p:CustomBeforeMicrosoftCommonProps=$PWD\.sonarlint\sonar-local.props
```

A clean run means a clean Sonar run in CI. The opt-in lives in
`.sonarlint/sonar-local.props` (analyzer package) and `.sonarlint/sonar-local.globalconfig`
(rule severities — it raises the rules CI reports that the analyzer package ships disabled,
and silences the ones CI's quality profile does not report). Nothing imports these
automatically, so normal builds, the CI pipeline, and packaging are unaffected.

### Test and coverage output

A test run writes everything under the coverage output directory, `coverage` by default,
resolved against the workspace rather than the process directory:

| Path | What it is |
|------|-----------|
| `coverage/coverage.xml` | One report for the whole run, merged across every test project |
| `coverage/TestResults/<guid>.xml` | One coverage report per test project, as the test platform named it |
| `coverage/TestResults/<Project>_<tfm>_<arch>.trx` | One test result file per test project |

`coverage/TestResults` is emptied at the start of every run, so a report an earlier run left
behind is never merged into a later one.

The TRX files also decide what an exit code of 7 means. Microsoft.Testing.Platform returns 7 when a
test host exits unexpectedly. That covers the coverage collector dropping its pipe at teardown,
which is harmless, and also a stack overflow, `Environment.FailFast` or a native crash, which can
leave tests unrun. A host that dies still gets a TRX, but marked `Failed` with nothing counted. So
an exit-7 run is accepted, with a warning, only when every TRX shows outcome `Completed` and no
failed, error, timeout or aborted tests. Otherwise the run fails and names the incomplete projects.
It is never retried, because a retry let an intermittent crash pass (#223).

Neither the coverage filename nor the TRX filename is passed to `dotnet test`. One invocation
runs every test project and hands each the same arguments, so a fixed name made every project
overwrite the one before it, and what survived was a single project's coverage and a single
project's test results standing in for the whole repository. What the scanner then reported
depended on which project finished last.

Merging uses `dotnet-coverage`, installed on demand into a directory under the system temp path
and invoked by absolute path, because a tool installed mid-run is not necessarily on the PATH the
process inherited. `DotNetService` takes that directory as an optional constructor argument. A run
with one test project copies its single report and installs nothing. A merge that fails throws:
falling back to one project's report is the defect this replaced.

These paths are what consumers point SonarCloud at, so changing them is a breaking change for
`sonar.cs.vscoveragexml.reportsPaths` (`coverage/**/coverage.xml`) and
`sonar.cs.vstest.reportsPaths` (`coverage/**/*.trx`).

## CLI Command Tree

```
ktsubuild
├── ci            # Full CI/CD pipeline (metadata + build + test + iOS validation + release)
│   Options: --workspace, --configuration, --verbose, --dry-run, --version-bump
├── build         # Build workflow (restore + build + test)
│   Options: --workspace, --configuration, --verbose
├── release       # Release workflow (pack + publish + GitHub release)
│   Options: --workspace, --configuration, --verbose, --dry-run, --version-bump
├── version
│   ├── show      # Display version info (version, tag, increment, reason)
│   ├── bump      # Calculate and print next version
│   └── create    # Write VERSION.md
├── metadata
│   ├── update    # Update all metadata files (--no-commit)
│   ├── license   # Generate LICENSE.md and COPYRIGHT.md
│   └── changelog # Generate CHANGELOG.md
└── ios
    ├── build     # Build iOS head(s) for simulator + device, unsigned (macOS only)
    │   # Options: --workspace, --configuration, --verbose, --dry-run, --project, --runtime, --require-framework
    ├── package   # Provision toolchain + stamp version + sign + archive .ipa (macOS only)
    │   # Options: --workspace, --configuration, --verbose, --dry-run, --project, --runtime, --framework, --version, --build-number, --bundle-id
    └── upload    # Upload the signed .ipa to TestFlight (macOS only)
        # Options: --workspace, --configuration, --verbose, --dry-run, --project, --ipa
```

`--dry-run` on the three `ios` subcommands reports what would happen (the detected heads, the
target framework, version and build number, the archives to upload, and whether signing and the
App Store Connect key are configured) and exits 0. It runs on any host, starts no `security`,
`dotnet build`/`publish` or `xcrun` process, and logs only whether each secret is set.

The `ci` command auto-detects iOS heads and runs the unsigned iOS validation
build as part of the pipeline (after build/test, before release), so a consumer
with a `net*-ios` head does not need a separate `ios build` invocation in their
`ci` job. The decision is the pure `IosBuildService.ClassifyForCi(headCount,
hostIsMacOs)` function (mirroring `DotNetService.CanPlatformBuildOnHost`): no
heads is a silent no-op, heads on a non-macOS host log the detected count and
skip (iOS builds only on macOS, so the real build runs on a macOS `ci` job), and
heads on macOS run `IosBuildService.BuildAsync` for both runtimes. The
auto-detected path runs without `--require-framework`; a consumer that needs the
embedded-frameworks assertion still calls `ios build --require-framework` directly.
The signed `package`/`upload` path stays explicit (it is release-tag gated), so
`ci` never touches signing material.

The `ios build` command is the pull-request validation path for iOS consumers
(plan phase 2). It auto-detects iOS heads (executable projects with a `net*-ios`
target framework, including ones that also target `net10.0`, or whose framework comes
from `ktsu.Sdk.iOS`), builds each for `iossimulator-arm64` and `ios-arm64` with
`-f` pinned to the iOS framework and signing disabled (`-p:EnableCodeSigning=false`, no secrets), and verifies the
device `.app` bundle was produced. `--require-framework <name>` (repeatable)
fails the device build when a named native framework (for example
`libSkiaSharp`) is not embedded in the bundle, catching the asset-resolution
launch crash in CI. On a non-macOS host the command logs a skip and exits 0, so
it is safe to call unconditionally.

The `ios package` command is the signed release path (plan phase 3). It gates on
`IOS_SIGNING_AVAILABLE`: with no signing material it no-ops and exits 0, so it is
also safe to call unconditionally (forks and contributors without secrets still
get a green run). When signing is available it selects the pinned Xcode and
installs the pinned iOS workload (both optional, via `IOS_XCODE_VERSION` /
`IOS_WORKLOAD_VERSION`), stamps `CFBundleShortVersionString` (the numeric core of
KtsuBuild's computed version, since App Store Connect rejects a prerelease such as
`1.4.3-pre.1`; an explicit `--version` that is not one to three integers fails before any
provisioning) and `CFBundleVersion` (the build number, defaulting to
`GITHUB_RUN_NUMBER`) into each head's `Info.plist` with `PlistBuddy`, imports the
distribution certificate into a temporary `build.keychain` (with the OpenSSL 3DES
transcode fallback for stubborn `.p12` files), installs the provisioning profile,
and runs `dotnet publish -p:ArchiveOnBuild=true -p:BuildIpa=true` to produce a
signed `.ipa`. Afterwards, whether archiving succeeded or failed, it restores the host's
previous default keychain, deletes `build.keychain` and deletes the installed profile, so a
self-hosted Mac or a local run is left as it was and a second run does not collide with the
first. The signing inputs carry secrets and are never logged; only the
`IosSigningAvailable` boolean surfaces in output.

The `ios upload` command is the TestFlight delivery path (plan phase 4). It gates
on `IOS_SIGNING_AVAILABLE` the same way as `package`, so it is also safe to call
unconditionally. When signing is available it locates the produced `.ipa` (either
the `--ipa` path, or by searching each detected head's `bin` directory; finding
none fails the command, naming each head and `bin` directory searched), installs
the App Store Connect API key (`.p8`) under `~/.appstoreconnect/private_keys`, and
runs `xcrun altool --upload-app --type ios --apiKey … --apiIssuer …` for each
archive. `altool`'s exit code is unreliable (it has returned `0` on an App Store
Connect validation failure), so the command also scans the captured output for the
`UPLOAD FAILED` / `Failed to upload package` strings and fails on either signal.
The API key is a secret and is never logged; the decoded `.p8` is wiped after the
run.

## Architecture

### Key Design Patterns

- **Interface-first**: All services implement interfaces from `KtsuBuild.Abstractions`
- **Constructor injection**: Services accept dependencies via constructors
- **DI at entry point only**: `Program.cs` resolves `IProcessRunner` and `IBuildLogger` from DI; other services are created manually in command handlers
- **CancellationToken everywhere**: All async methods accept `CancellationToken`
- **Polyfill for downlevel TFMs**: Uses `Polyfill` package with `#if !NET10_0_OR_GREATER` guards

### Service Dependency Graph

```
Program.Main() → DI Container
├── IProcessRunner → ProcessRunner
└── IBuildLogger → BuildLogger

Command handlers create services manually:
├── GitService(IProcessRunner, IBuildLogger)
├── GitHubService(IProcessRunner, IGitService, IBuildLogger)
├── BuildConfigurationProvider(IGitService, IGitHubService)
├── DotNetService(IProcessRunner, IBuildLogger)
├── MetadataService(IGitService, IBuildLogger)
├── NuGetPublisher(IProcessRunner, IBuildLogger)
└── ReleaseService(IDotNetService, INuGetPublisher, IGitHubService, IBuildLogger)
```

### System.CommandLine 2.0.3 Conventions

This project uses System.CommandLine 2.0.3 (GA release), which has important differences from earlier betas:

- **Option constructor**: Second positional arg is an alias, NOT a description. Use object initializer for Description:
  ```csharp
  // CORRECT:
  new Option<bool>("--no-commit") { Description = "Don't commit changes" }
  // WRONG (second arg is alias, not description):
  new Option<bool>("--no-commit", "Don't commit changes")
  ```
- **Option.Name** includes the `--` prefix: `o.Name == "--no-commit"`, not `"no-commit"`
- **SetAction** pattern: Commands define structure in Command subclasses; `Program.cs` wires up handlers via `SetAction`
- **CA1010 suppression**: `Command` implements `IEnumerable` for collection initializer support, triggering false positives

### Shared GlobalOptions

`GlobalOptions` defines static `Option<T>` instances (`Workspace`, `Configuration`, `Verbose`, `DryRun`, `VersionBump`) shared across multiple commands. These are added to commands via `Options.Add()`.

The `VersionBump` option accepts: `auto` (default), `patch`, `minor`, or `major`. When specified, it overrides automatic version detection.

## Environment Variables

The `BuildConfigurationProvider.CreateFromEnvironmentAsync()` reads:

| Variable | Source in GitHub Actions |
|----------|------------------------|
| `GITHUB_SERVER_URL` | Auto-set |
| `GITHUB_REF` | Auto-set |
| `GITHUB_SHA` | Auto-set |
| `GITHUB_REPOSITORY` | Auto-set (parsed as owner/repo) |
| `GITHUB_TOKEN` / `GH_TOKEN` | `${{ github.token }}` |
| `NUGET_API_KEY` | `${{ secrets.NUGET_KEY }}` |
| `KTSU_PACKAGE_KEY` | `${{ secrets.KTSU_PACKAGE_KEY }}` |
| `EXPECTED_OWNER` | Hardcoded per-project (e.g., `ktsu-dev`) |

iOS signing inputs (read by the same provider, consumed by `ios package`). All
but the first carry secrets and are never logged:

| Variable | Purpose |
|----------|---------|
| `IOS_SIGNING_AVAILABLE` | Boolean gate (`true`) for the signing/upload path |
| `IOS_CODESIGN_KEY` | Distribution certificate common name (`CodesignKey`) |
| `IOS_PROVISION_NAME` | Provisioning profile name (`CodesignProvision`) |
| `IOS_CERT_P12_BASE64` | Base64 `.p12` distribution certificate |
| `IOS_CERT_P12_PASSWORD` | Password for the `.p12` |
| `IOS_KEYCHAIN_PASSWORD` | Password for the temporary signing keychain |
| `IOS_PROVISIONING_PROFILE_BASE64` | Base64 `.mobileprovision` |
| `IOS_XCODE_VERSION` | Pinned Xcode version (optional, e.g. `26.3`) |
| `IOS_WORKLOAD_VERSION` | Pinned iOS workload rollback entry (optional, e.g. `26.2.10233/10.0.100`) |

App Store Connect inputs (read by the same provider, consumed by `ios upload`).
The key is a secret and is never logged:

| Variable | Purpose |
|----------|---------|
| `APP_STORE_CONNECT_KEY_BASE64` | Base64 App Store Connect API key (`.p8`) |
| `APP_STORE_CONNECT_KEY_ID` | API key identifier (`--apiKey`, names the `AuthKey_{id}.p8` file) |
| `APP_STORE_CONNECT_ISSUER_ID` | API issuer identifier (`--apiIssuer`) |

## Version Calculation

Version bumps can be controlled three ways (in order of precedence):

1. **CLI/GitHub Actions `--version-bump` option**: Explicitly force `major`, `minor`, or `patch`
2. **Commit message tags**: `[major]`, `[minor]`, `[patch]`, `[pre]`, `[skip ci]`
3. **Auto-detection** (when no tag and no forced bump):
   - Public API diff analysis (added/removed public or protected types, methods, properties, fields, events, constructors) → minor. Only declarations that appear on one side of a file's diff count, so a body- or initializer-only edit to a one-line member is a patch. Files under test projects (`*.Test`, `*.Tests`, `*.UnitTests`, `*.IntegrationTests`) or `test`/`tests` folders are left out
   - Meaningful code changes → patch
   - Bot/merge commits only → prerelease

Key classes: `VersionCalculator`, `CommitAnalyzer`, `VersionInfo`, `VersionType` enum.

**Method signature:**

```csharp
Task<VersionInfo> GetVersionInfoAsync(
    string workingDirectory,
    string commitHash,
    string initialVersion = "1.0.0",
    VersionType? forcedVersionType = null, // NEW: overrides auto-detection
    CancellationToken cancellationToken = default)
```

## Testing Conventions

- Framework: MSTest.Sdk with `Microsoft.Testing.Platform` runner (configured in `global.json`)
- Mocking: NSubstitute
- Test naming: CA1707 suppressed (underscores allowed)
- CA1515 suppressed (test classes must be public for MSTest discovery)
- Temp directory names in tests must avoid containing "Test", "Demo", "Example", or "Sample" — `ProjectDetector.IsTestOrDemoProject()` uses substring matching on directory names

## Embedded Resources

`scripts/LICENSE.template` is embedded as `Templates/LICENSE.template` in the core library and used by `LicenseGenerator` to produce LICENSE.md files.

## CI/CD Workflow

The `.github/workflows/dotnet.yml` self-hosts by cloning and running KtsuBuild directly. The workflow supports manual triggering with version bump control.

### Workflow Features

- **Automatic triggers**: push to main, pull requests, daily schedule (11 PM UTC)
- **Manual trigger** (`workflow_dispatch`): Allows selecting version bump type (auto, patch, minor, major)
- **Concurrency control**: Only one workflow per branch runs at a time

### Manual Workflow Dispatch

```yaml
workflow_dispatch:
  inputs:
    version-bump:
      description: 'Version bump type'
      required: false
      default: 'auto'
      type: choice
      options:
        - auto
        - patch
        - minor
        - major
```

### Consumer Project Integration

Consumer projects clone KtsuBuild and invoke:

```yaml
- name: Clone KtsuBuild
  run: |
    dotnet tool install ktsu.KtsuBuild.Tool --tool-path "${{ runner.temp }}/ktsubuild"
    "${{ runner.temp }}/ktsubuild" >> $env:GITHUB_PATH

- name: Run KtsuBuild CI Pipeline
  shell: pwsh
  env:
    GH_TOKEN: ${{ github.token }}
    NUGET_API_KEY: ${{ secrets.NUGET_KEY }}
    KTSU_PACKAGE_KEY: ${{ secrets.KTSU_PACKAGE_KEY }}
    EXPECTED_OWNER: ktsu-dev
  run: |
    $versionBump = "${{ github.event.inputs.version-bump }}"

    # Build arguments array - only add --version-bump if explicitly set (backward compatible)
    $args = @("ci", "--workspace", "${{ github.workspace }}", "--verbose")
    if (![string]::IsNullOrEmpty($versionBump) -and $versionBump -ne "auto") {
      $args += @("--version-bump", $versionBump)
    }

    & ktsubuild @args
```

### iOS Pull-Request Validation

A consumer with a `net*-ios` head adds a macOS job for unsigned build validation.
Only the macOS runner lives in the consumer workflow. Before building, `ios build`
(and the `ci` iOS auto-run on macOS) selects the Xcode pinned by `IOS_XCODE_VERSION`
and installs the iOS workload pinned by `IOS_WORKLOAD_VERSION`, the same pins
`ios package` applies, and fails if the workload can't be installed. With neither
pin set it builds with the host's toolchain as-is.

`IOS_XCODE_VERSION` names one Xcode exactly: `26.0` selects `Xcode_26.0.app` (or
`Xcode_26.0.0.app`), never `Xcode_26.0.1.app` or a beta, and fails naming what it found
when no exact match exists. `xcode-select -s` changes the developer directory for the
whole machine, so `ios build`, `ios package` and the `ci` iOS step record it first and
put it back when they finish, whether they passed or failed:

```yaml
ios-build:
  runs-on: macos-latest
  steps:
    - uses: actions/checkout@v4
    - uses: actions/setup-dotnet@v4
    - run: |
        dotnet tool install ktsu.KtsuBuild.Tool --tool-path "${{ runner.temp }}/ktsubuild"
        "${{ runner.temp }}/ktsubuild" >> $env:GITHUB_PATH
    - run: >
        ktsubuild ios build --workspace "${{ github.workspace }}" --verbose
        --require-framework libSkiaSharp
      env:
        IOS_XCODE_VERSION: ${{ vars.IOS_XCODE_VERSION }}
        IOS_WORKLOAD_VERSION: ${{ vars.IOS_WORKLOAD_VERSION }}
```

### iOS Signed Packaging

On a release tag, a second macOS job archives a signed `.ipa`. The signing
material lives in a protected `ios-release` environment; the toolchain pins and
the build/sign/archive logic now live in the tool, so the job is thin. The
command no-ops when `IOS_SIGNING_AVAILABLE` is not `true`, so it is safe to call
unconditionally:

```yaml
ios-package:
  needs: ios-build
  if: startsWith(github.ref, 'refs/tags/ios-v')
  runs-on: macos-latest
  environment: ios-release
  env:
    IOS_SIGNING_AVAILABLE: ${{ secrets.IOS_SIGNING_AVAILABLE }}
    IOS_CODESIGN_KEY: ${{ secrets.IOS_CODESIGN_KEY }}
    IOS_PROVISION_NAME: ${{ secrets.IOS_PROVISION_NAME }}
    IOS_CERT_P12_BASE64: ${{ secrets.IOS_CERT_P12_BASE64 }}
    IOS_CERT_P12_PASSWORD: ${{ secrets.IOS_CERT_P12_PASSWORD }}
    IOS_KEYCHAIN_PASSWORD: ${{ secrets.IOS_KEYCHAIN_PASSWORD }}
    IOS_PROVISIONING_PROFILE_BASE64: ${{ secrets.IOS_PROVISIONING_PROFILE_BASE64 }}
    APP_STORE_CONNECT_KEY_BASE64: ${{ secrets.APP_STORE_CONNECT_KEY_BASE64 }}
    APP_STORE_CONNECT_KEY_ID: ${{ secrets.APP_STORE_CONNECT_KEY_ID }}
    APP_STORE_CONNECT_ISSUER_ID: ${{ secrets.APP_STORE_CONNECT_ISSUER_ID }}
    IOS_XCODE_VERSION: "26.3"
    IOS_WORKLOAD_VERSION: "26.2.10233/10.0.100"
  steps:
    - uses: actions/checkout@v4
    - uses: actions/setup-dotnet@v4
    - run: |
        dotnet tool install ktsu.KtsuBuild.Tool --tool-path "${{ runner.temp }}/ktsubuild"
        "${{ runner.temp }}/ktsubuild" >> $env:GITHUB_PATH
    - run: >
        ktsubuild ios package --workspace "${{ github.workspace }}" --verbose
    - run: >
        ktsubuild ios upload --workspace "${{ github.workspace }}" --verbose
```

The `ios upload` step reuses the `.ipa` produced by `ios package` in the same
workspace, so it must run on the same runner after the package step. It no-ops the
same way when `IOS_SIGNING_AVAILABLE` is not `true`.

## Serena MCP Plugin Integration

This project is configured for use with the [Serena MCP plugin](https://github.com/oraios/serena), enabling symbol-based code navigation and editing.

### Configuration

`.serena/project.yml`:
- **Language server**: C# (roslyn OmniSharp)
- **Encoding**: UTF-8
- **Gitignore integration**: Enabled
- **Read-only mode**: Disabled (editing allowed)

### Serena Cache

The `.serena/cache/` directory contains language server caches and is excluded from version control via `.serena/.gitignore`.

## Common Pitfalls

- **System.CommandLine Option constructor**: Always use initializer syntax for Description (see above)
- **Option.Name includes `--`**: Lookups must use `o.Name == "--no-commit"`, not `"no-commit"`
- **Test temp directory names**: Avoid names containing "Test" to prevent false positives in `IsTestOrDemoProject`
- **Multi-targeting warnings**: Lower TFMs (net5.0, net6.0, net7.0) produce warnings from newer packages — these are expected
- **Shared static options**: `GlobalOptions` instances can only have one parent command in System.CommandLine
- **Version bump override**: When `--version-bump` is specified, it completely overrides commit tag detection and auto-detection
- **Git identity scope**: `GitService.SetIdentityAsync` writes `--local`, never `--global`. `release` and `ci` are documented as runnable by hand, and a global write rewrote the developer's machine-wide identity so every later commit in every repository on that machine was authored by the build. Prefer `EnsureIdentityAsync`, which writes the build's identity only when the repository has none of its own, so a local run commits as the developer
