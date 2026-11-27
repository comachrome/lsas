# Project Overview

LightSteamAccountSwitcher (LSAS) is a lightweight, native Windows application built with .NET and WPF (MVVM) for fast switching between Steam accounts. It is a "Lite" hard fork of the TcNo Account Switcher, focusing exclusively on Steam account management by stripping away all non-native dependencies (such as ASP.NET, Blazor, and external web servers) to provide a clean, high-performance, and portable alternative.

## Repository Structure

* `.github/` – GitHub Actions workflows for CI/CD and release automation.
* `assets/` – Static assets, such as logos and images for the README.
* `src/` – Source code directory containing all .NET projects.
  * `LightSteamAccountSwitcher/` – Main executable project containing the WPF application, UI, and ViewModels.
  * `LightSteamAccountSwitcher.Core/` – Core business logic, models, and shared utilities.
  * `LightSteamAccountSwitcher.Steam/` – Steam-specific integration logic, caching, and VDF parsing.
  * `LightSteamAccountSwitcher.Windows/` – Windows-specific interoperability (Registry, Processes, Shortcuts).
* `LightSteamAccountSwitcher.slnx` – .NET Solution file orchestrating the sub-projects.

## Build & Development Commands

```bash
# Restore dependencies
dotnet restore LightSteamAccountSwitcher.slnx

# Run locally (Debug)
dotnet run --project src/LightSteamAccountSwitcher/LightSteamAccountSwitcher.csproj

# Build Release (win-x64, single file publish)
dotnet publish src/LightSteamAccountSwitcher/LightSteamAccountSwitcher.csproj -c Release -r win-x64 -p:DebugType=None -o ./publish
```
> TODO: Add commands for install, test, lint, type-check, and debug.

## Code Style & Conventions

* **Language**: C# targeting `.NET 11.0` with `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`.
* **Architecture**: Strictly MVVM (Model-View-ViewModel) utilizing `CommunityToolkit.Mvvm`.
* **Naming**: Standard C# conventions (PascalCase for classes/methods/properties, camelCase for locals).
* > TODO: Define formal lint config, `.editorconfig`, code formatting rules, and commit-message templates.

### Anti-Patterns & C# Rules (Strict)

* **No Async-over-Sync (`.GetAwaiter().GetResult()`)**: Never block threads synchronously on asynchronous tasks. This causes WPF deadlocks and thread starvation. Always `await` natively.
* **No `async void` (Except Events)**: Never use `async void` in business logic or application lifecycle methods (e.g., `App.OnStartup`). Unhandled exceptions inside `async void` cannot be caught and will crash the application. The ONLY acceptable use case is for explicit UI event handlers (e.g., `Button_Click`). For asynchronous startup logic, use `Task.Run()` safely with `try-catch`.
* **No `-Async` Suffixes**: Do not append `Async` to method names. Use standard verbs (e.g., `Save` instead of `SaveAsync`), as the `Task` return type inherently implies asynchrony.
* **Strict Cancellation Tokens**: Do not use optional default tokens in signatures (`CancellationToken cancellationToken = default`). Force the caller to provide a token explicitly. Avoid hardcoding `CancellationToken.None` in high-level UI flows; instead, utilize a unified Application-Lifetime token (e.g., tied to `App.OnExit`) or localized command tokens.

## Architecture Notes

```mermaid
flowchart TD
    UI[WPF UI Layer\n(LightSteamAccountSwitcher)] --> Core[Core Logic\n(.Core)]
    UI --> Windows[Windows Interop\n(.Windows)]
    UI --> Steam[Steam Integration\n(.Steam)]
    Steam --> Core
    Windows --> Core
```
The application is structured into modular components. The main executable (`LightSteamAccountSwitcher`) drives the WPF interface and coordinates tasks via ViewModels. It delegates Steam data fetching and VDF parsing to `.Steam` and native OS interactions (registry reads, shortcut creation, process management) to `.Windows`.

## Testing Strategy

> TODO: There are currently no formal test projects (Unit, Integration, or E2E) configured in the repository. Introduce test projects (e.g., xUnit or NUnit) to validate Core and Steam functionality, and outline how to run them locally and in CI.

## Security & Compliance

* **License**: Derivative work licensed under the GNU General Public License v3.0 (GPLv3).
* **Dependencies**: Minimal external footprint (relies only on `CommunityToolkit.Mvvm` and `VdfSerializer`).
* **Design**: No external web servers, avoiding network exposure or web-tech bloat.
* > TODO: Document secrets handling, automated dependency-scanning, and guardrails.

## Agent Guardrails

* **DO NOT** introduce ASP.NET, Blazor, WebView2, or web-based UI frameworks. The goal is a purely native WPF application.
* **Architecture Rules**: Ensure all new UI logic adheres strictly to MVVM using `CommunityToolkit.Mvvm`. No code-behind logic unless absolutely necessary.
* **Dependencies**: Ask for user approval before adding new NuGet packages. Keep the project lightweight.
* **CI/CD**: Do not modify `.github/workflows/build-release.yml` without explicit user consent.

## Extensibility Hooks

> TODO: Explicit extensibility hooks, plugin points, env vars, or feature flags are not currently defined.

## Further Reading

* [README.md](README.md) – General project overview, goals, and credits.
* > TODO: Add relative links to deeper docs (e.g., `docs/ARCH.md`, ADRs).
