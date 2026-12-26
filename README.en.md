# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus is a desktop Git client for Windows, Linux and macOS built with .NET 10, Avalonia 12 and Rust. Explore the commit graph, compare files, manage linked worktrees and fetch updates across repositories in one window. Stage selected changes, review diffs, resolve conflicts and undo operations in the same window.

**[Download](https://github.com/hebin123456/ForkPlus/releases/latest)** · [Release notes](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> For the build environment and compile steps, see [BUILDING.md](BUILDING.md).

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## Key Features

- **Cross-platform**: Avalonia 12 based cross-platform UI layer; CI produces Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64 builds in parallel, published self-contained (no .NET runtime installation needed)
- **Multi-language support**: Built-in English, Simplified Chinese, Traditional Chinese, Japanese, Korean, French, German, Spanish, extensible with more languages via JSON files
- **Multiple themes**: 22 built-in preset skins (Light/Dark, Solarized, GitHub, Dracula, Monokai, and red/orange/yellow/green/cyan/blue/purple each with both a light and a dark variant) plus user-customizable color overrides applied instantly
- **[Workspace Overview](docs/evidence/e2e/workspace-overview/01-workspace.png)** Compare changes, conflicts and upstream differences across repositories, linked worktrees and Git MM subrepositories. Workspace membership persists when you close a tab.
- **Batch fetch** fetches updates for selected repositories in Workspace Overview without merging. Stop the batch or retry just the failed rows.
- **Git MM sync** Check locally discovered repositories, including hidden ones, before syncing. Review HEAD, commit and file changes even after an interruption. Forced sync requires confirmation each time.
- **Change tasks** Group files by task and keep commit drafts per worktree. AI can suggest groups on request. Filtering keeps all staged files visible. Switch worktrees from the Branch menu.
- **Git 2.56+** Preview merged local branches, locate shared and worktree-specific directories, or stage only selected files with resolved conflicts.
- **Contribution heatmap**: GitHub-style 53-week × 7-day commit heatmap with color-scale legend and statistics summary (total commits / longest streak / most active day); hovering shows the commit count and Top 3 authors of that day
- **Remote branch tracking**: The right-click "Track" action is a two-level menu grouped by remote with a pinned search box, for quickly locating branches among many remotes
- Install `git-ai` for AI attribution and statistics. Code review, commit messages and assisted development use the model service configured in Preferences.

## Tools and installation

| Tool | Availability | Purpose |
| --- | --- | --- |
| Git 2.56.1 | Included | Runs commits, fetches, pulls, pushes and worktree operations. |
| Git LFS | With bundled Git | Tracks large files. If using system Git, check that `git lfs version` works. |
| [Biturbo](https://github.com/hebin123456/Biturbo) | Included | Reads commits and refs, caches the commit graph, lays out treemaps and runs selected Git subprocesses. |
| [tokei](https://github.com/hebin123456/tokei) | Included | Counts code, comments and blank lines by language for the working tree, a branch or a tag. On Apple silicon this tool requires Rosetta 2. |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | Optional install | ForkPlus runs `git flow` to start and finish Git Flow branches. |
| [`git-mm` 3.0+](gitmm/README.en.md) | Optional install | Initializes a workspace from a manifest and synchronizes its repositories. |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | Optional install | Shows AI attribution and statistics for commits and individual changes. |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | Optional install | Adds file comparisons. Image and Hex views ship with ForkPlus. Choose a matching platform for additional plugins. |

### Git selection and credentials

All six release packages include Git 2.56.1. ForkPlus extracts it offline on first use. The `forkgitinstance` environment variable and a valid custom path take precedence. Select **ForkPlus Git** in Preferences to switch back.

Manage HTTP(S) accounts under **Preferences → Credentials**. Include the port when needed, as in `git.example.com:8443`. Git MM initialization and sync use ForkPlus.AskPass. Turning off “Never ask” clears the password saved by ForkPlus and keeps the user name. Git MM answers without a host stay in the current session. Protect `credentials.json`, which stores remembered passwords in plain text.

## Repository Layout

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # Main application source (Avalonia 12 cross-platform UI), XAML, assets
│   │   ├── Biturbo/           # P/Invoke bindings for the biturbo native library
│   │   ├── Languages/         # Localization translation files (JSON)
│   │   │   ├── zh-Hans.json   # Simplified Chinese
│   │   │   ├── zh-Hant.json   # Traditional Chinese
│   │   │   ├── ja-JP.json     # Japanese
│   │   │   ├── ko-KR.json     # Korean
│   │   │   ├── fr-FR.json     # French
│   │   │   ├── de-DE.json     # German
│   │   │   ├── es-ES.json     # Spanish
│   │   │   └── README.md      # Language file format description
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH password prompt helper
│   ├── ForkPlus.RI/           # Interactive rebase editor helper
│   ├── ForkPlus.AutoUpdater/  # Auto-update helper (downloads, verifies, replaces the install directory, and restarts the main app)
│   ├── ForkPlus.Plugins.Abstractions/ # Plugin contracts (IDiffViewPlugin / IPluginMetadata, etc., shared by host and plugins)
│   ├── ForkPlus.Plugins.Ui/   # Diff-view UI components shared by the host and built-in plugins
│   ├── ForkPlus.Plugins.Image/# Built-in image diff plugin (distributed under the plugins/<AssemblyName>/ directory)
│   ├── ForkPlus.Plugins.Hex/  # Built-in binary / Hex diff plugin (same as above)
│   ├── ForkPlus.Tests/        # xUnit unit tests (incl. Avalonia.Headless UI smoke tests)
│   ├── ForkPlus.AskPass.Tests/# AskPass helper unit tests
│   ├── ForkPlus.RI.Tests/     # RI helper unit tests
│   ├── ForkPlus.AutoUpdaterTests/ # Auto-updater helper unit tests
│   └── ForkPlus.Plugins.Tests/# Plugin contracts and built-in plugin unit tests
├── third_party/               # Native binaries fetched at build time (see "biturbo native library" below)
├── gitmm/                     # git mm workflow reference docs
└── .github/workflows/         # GitHub Actions CI config
```

## Build

### Prerequisites

- Windows 10 or later / Linux / macOS (cross-platform)
- .NET 10 SDK
- IDE (optional): Visual Studio 2026 (Windows; open the solution with one click via `OpenForkPlusInVS2026.cmd` in the repo root), Rider, or VS Code
- If you choose a separate [Git](https://github.com/hebin123456/git-release/releases) installation, use 2.31 or later. We recommend 2.40 or later. Git MM requires a separate `git-mm` 3.0+ installation. Set its path in Preferences.

### Build Steps

The first build needs access to NuGet and GitHub. Run this command at the repository root.

```bash
dotnet build ForkPlus.sln -c Release
```

Publishing downloads the Git archive for the target platform from [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) and checks its SHA-256 against [BundledGit.props](src/ForkPlus/Git/BundledGit.props). A regular `dotnet build` does not bundle Git.

Alternatively, open `ForkPlus.sln` in the repo root directly with Visual Studio 2026.

### biturbo native library

The biturbo native add-on (Rust) provides repository treemap layout, commit-graph caching, revision header parsing, and more. **The binary is not committed to this repo**; instead it is fetched at build time from the latest release of the [Biturbo repository](https://github.com/hebin123456/Biturbo), selecting the file per platform:

| Platform | File |
|----------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so` (download the `libbiturbo-arm64.so` asset from the Biturbo release and rename it) |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

Mechanics (see [ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)):

- `RestoreBiturbo` target (`BeforeTargets=Build`): automatically downloads the native library for the current platform when missing (PowerShell on Windows, bash + curl on Linux/macOS selecting `.so` / `.dylib` via `uname -s` and branching to aarch64 on Linux via `uname -m`, with retries)
- `CopyHelperExecutables` / `PublishHelperExecutables` targets (`AfterTargets=Build` / `Publish`): copy the native library and the AskPass/RI helper outputs to the Build / Publish directories
- `.gitignore` already excludes these files under `third_party/`

Therefore the first build requires network access to GitHub; on CI the workflow downloads and verifies them explicitly (non-empty and >1MB), with the csproj `RestoreBiturbo` as a fallback.

### tokei

[tokei](https://github.com/XAMPPRocky/tokei) (MIT licensed) powers the "lines of code" panel. At build time the **prebuilt binary** is fetched from the latest release of the [hebin123456/tokei](https://github.com/hebin123456/tokei) repository, so no local Rust toolchain is needed:

- Windows x64 / ARM64 → bare exe, saved as `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz (containing a bare `tokei` binary), extracted to `third_party/tokei`
- Linux arm64 uses the `tokei-aarch64-unknown-linux-gnu.tar.gz` asset; the macOS asset is x86_64 and runs on Apple Silicon via Rosetta 2

Same mechanism as biturbo: the `RestoreTokei` target (`BeforeTargets=Build`) fetches it automatically, CI downloads and verifies it explicitly, and `.gitignore` excludes the artifacts.

### OxyPlot.Avalonia source

The charting library [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia) (MIT licensed) powers the plotting controls of the statistics panel. **The official repository is stuck on Avalonia 11 and publishes no binaries**; this repo consumes the **prebuilt NuGet package** published by the [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork (compiled natively against Avalonia 12.1.1, dual-targeting net8.0 / net10.0):

- Package versions carry an `-avalonia12.x` prerelease suffix (e.g. `2.1.2-avalonia12.1`), never colliding with the official `2.1.2` on nuget.org (which targets Avalonia 11); restores only ever hit the fork package
- At build time, `OxyPlot.Avalonia.<version>.nupkg` is downloaded from the fork's latest Release into `third_party/nuget/` (a local directory source registered by the repo-root `nuget.config`) and restored via `PackageReference`
- Fetch mechanism: the `RestoreOxyPlotAvalonia` target in ForkPlus.csproj (`BeforeTargets=Restore;Build`, for local development) plus an explicit CI download step (build.yml, working around MSBuild Exec differences on macOS runners); `.gitignore` excludes the artifacts
- Upgrading = change `AvaloniaVersion` in the fork, tag `v*` and publish a new Release; on this side, only the single `OxyPlotAvaloniaPackageVersion` point in `ForkPlus.csproj` needs changing

### Continuous Integration

[GitHub Actions](.github/workflows/build.yml) · The default workflow builds six targets and runs tests on Linux. A push of a `v*` tag publishes a release after the builds and tests pass. Manual runs also support a tests-only option.

| Matrix | Runner | RID |
|--------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm (native ARM64 runner, free for public repos) | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm (native ARM64 runner, free for public repos) | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest (cross-publish on Apple Silicon) | osx-x64 |

Packages include the .NET 10 runtime, Git, AskPass, RI, the updater, Biturbo, tokei, language files and the Image and Hex plugins. [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## Tests

- Unit tests: `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj` (incl. Avalonia.Headless UI smoke and end-to-end tests, cross-platform, run together with unit tests)
- CI runs the full suite (incl. AskPass / RI helper tests) on an ubuntu runner on tag builds and manual dispatch; it depends on gitflow-avh and git-lfs (see the workflow comments)

## Multi-language Support

### Built-in Languages

| Language Code | Display Name | Status |
|---------------|-------------|--------|
| `en` | English | Source language |
| `zh-Hans` | 简体中文 | Complete |
| `zh-Hant` | 繁體中文 | Complete |
| `ja-JP` | 日本語 | Complete |
| `ko-KR` | 한국어 | Complete |
| `fr-FR` | Français | Complete |
| `de-DE` | Deutsch | Complete |
| `es-ES` | Español | Complete |

### Adding a New Language

Create a new `<language-code>.json` file in the `src/ForkPlus/Languages/` directory—no code changes required. File format:

```json
{
  "code": "ko",
  "name": "한국어",
  "translations": {
    "Preferences": "환경설정",
    "General": "일반",
    "Commit": "커밋"
  }
}
```

See [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md) for details.

### Internationalization API

The codebase uses the following APIs for internationalization:

- `PreferencesLocalization.Current("English text")` — Simple string translation
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — Parameterized string translation
- `PreferencesLocalization.Translate(text, language)` — Translation for a specific language

## Download

- CI build artifacts (manual, untagged runs): [Actions](https://github.com/hebin123456/ForkPlus/actions) page → the corresponding build run → Artifacts (self-contained, bundling the .NET 10 runtime; nothing to install)
- Official releases: [Releases page](https://github.com/hebin123456/ForkPlus/releases) (self-contained, bundling the .NET 10 runtime; nothing to install, ZIP files for six platforms)
- For changes in each version, see the [Release Notes](RELEASE_NOTE.md) (including the WPF edition history)

## Development Conventions

- When modifying the application itself, stay within `src/ForkPlus`; runtime binaries under `third_party/` (the biturbo native library, tokei) are fetched automatically at build time—do not commit binaries manually
- Builds reuse existing files in `third_party/`. To update Biturbo or tokei, move the old platform binary aside before rebuilding.
- OxyPlot.Avalonia is consumed as a prebuilt nupkg from the [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork (compiled against Avalonia 12.1.1; the official package is stuck on Avalonia 11 and its XAML IL throws MissingMethodException on 12 at runtime), fetched at build time from that fork's latest release

## License

This project is open source under the [MIT License](LICENSE).

Copyright (c) 2026 hebin123456
