# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Llama is a Windows 11 system-tray app (WinUI 3, .NET 10, Windows App SDK self-contained) that manages a local llama.cpp `llama serve` process and talks to it over REST. It is a port of the macOS app (Llama-macOS); many types and behaviors intentionally mirror their Mac counterparts (e.g. `LlamaManager.Shared` ↔ `.shared`, model logos, footer text), so "match the Mac app" is a recurring requirement.

## Pull requests

**Open pull requests ONLY against `devlitus/Llama-Windows` (the `origin` remote). NEVER, under any circumstances, open a PR, issue, or comment on the upstream repository `ggml-org/Llama-Windows`.** Always pass `--repo devlitus/Llama-Windows` (or `--base` on that repo) to `gh pr create`, and never push to an upstream remote.

## Commands

Requires the .NET 10 SDK on Windows. The WinUI app must be built per platform (`-r` + matching `-p:Platform`):

```bash
dotnet build LlamaApp.csproj -c Release -r win-x64   -p:Platform=x64
dotnet build LlamaApp.csproj -c Release -r win-arm64 -p:Platform=ARM64

# Tests (xUnit, two projects)
dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release   # net10.0, platform-agnostic
dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release                     # references the WinUI app, pinned to x64
dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release --arch x64          # same, on an ARM64 host

# Single test / class
dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj --filter "FullyQualifiedName~LlamaVersionTests"

# Runnable unpackaged build (what publish.yml produces)
dotnet publish LlamaApp.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true \
    -p:PublishReadyToRun=false -p:PublishSingleFile=false -o publish/win-x64
```

- `LlamaApp.Tests` building is also the check that the app itself compiles.
- CI restores with `-p:RestoreLockedMode=true`; every project has a committed `packages.lock.json`. Adding/changing a package reference requires updating the lock files (normal restore regenerates them) and committing them. `Directory.Build.props` pins `RuntimeIdentifiers` to `win-x86;win-x64;win-arm64` for all projects so one lock file serves every restore shape.
- The MSIX is only produced by Visual Studio MSBuild with `-p:GenerateAppxPackageOnBuild=true` (see `.github/workflows/_build.yml`); `dotnet build` never packs the Appx.
- Trimming/ReadyToRun are off for the MSIX: the app uses `dynamic` COM interop, and new JSON (de)serialization must go through the source-generated `*JsonContext` classes (`SettingsJsonContext`, `HubJsonContext`, `LlamaJsonContext`, `CommonJsonContext`, `ViewsJsonContext`) rather than reflection, to keep the trimmed zip channel free of IL trim warnings.

## Project layout

Dependency direction: `LlamaApp` (WinUI app, root folder) → `LlamaApp.LlamaCpp`, `LlamaApp.HuggingFace` → `LlamaApp.Common`. The library projects are plain `net10.0` (no WinUI), and expose internals to both test projects via `Properties/AssemblyInfo.cs`. The root `LlamaApp.csproj` excludes the sub-project folders from its globs via `DefaultItemExcludes` — new sub-projects must be added there. `LlamaApp.Catalog` is a near-empty stub.

- **`LlamaApp.LlamaCpp`** (namespace `LlamaApp.Llama`): `LlamaManager` (~5k lines, singleton `LlamaManager.Shared`, created once in `App.OnLaunched` via `Initialize`) owns the llama.cpp lifecycle: locating `llama.exe` on PATH, installing it via the official `install.ps1`, launching/adopting the server, the PID file (`%LOCALAPPDATA%\Llama\.llama.pid`) that distinguishes app-managed servers from user-started ones, the `GET /models` REST client, model downloads, and generated model presets (`model-context-presets.ini`) merged with user overrides (`~/.llama/models.user.ini`, `UserModelOverrides`). Also GGUF metadata parsing, memory-fit estimation (`MemoryFit`, `ModelMemoryEstimator`, `HardwareFitHeuristic`), and enrolled local model folders.
- **`LlamaApp.HuggingFace`**: Hub API client, search, catalog of recommended model families.
- **`LlamaApp.Common`**: shared primitives — `AppData` (`%LOCALAPPDATA%\Llama`), logging, `DeepLink` (`llama://` protocol), `InstanceHandoff` (single-instance forwarding of deep links/files to the running instance), `SecretProtector` (DPAPI), server auth/listen-address/web-origin policies, `UpdateChecker`, `HttpUserAgent`.
- **App (root)**: `App.xaml.cs` (startup, single-instance, deep-link dispatch, overlay summon), `TrayIconManager`, `Settings`/`SettingsWindow`, `GlobalHotkey` (Alt+Space overlay), `Notifications` (toasts), `StartupHelper`.
- **`Views/`**: `MainWindow` (the tray flyout, ~4k lines), `OverlayWindow` (WebView2 chat overlay), model list/details view models, and many `*Presentation` classes.

## Conventions

- **Presentation classes**: UI logic is extracted from XAML code-behind into pure static `Views/*Presentation.cs` (and similar) classes so it is unit-testable in `LlamaApp.Tests` without a WinUI runtime. Avoid WinRT-projected helpers (e.g. `Microsoft.UI.ColorHelper`) in these — the test host has no App SDK runtime ("class not registered"); use plain structs. Follow this pattern when adding UI behavior.
- **llama.cpp runtime pin**: `LlamaVersion.LLAMA_VERSION` (e.g. `b12970`) is the single source of truth for the installed runtime; the app refuses binaries older than the pin. Tests derive version boundaries from it via `RuntimePinFixture.Build(offset)`, so a pin bump should only need that constant changed.
- **App version bump**: change both `<Version>` in `LlamaApp.csproj` and `Identity@Version` in `Package.appxmanifest` (the release workflow overwrites the manifest version from the git tag).
- Comments in this codebase are long and explain *why* (platform quirks, Mac parity, past bugs); keep that style when changing non-obvious behavior.
- Commit messages use Conventional Commits with a scope, e.g. `fix(ui): ...`, `feat(models): ...`, `chore(runtime): ...`.
- Privacy: no telemetry. Outbound HTTP carries only the `HttpUserAgent` header (`llama-win/<version> (<windows build>; <arch>)`).
