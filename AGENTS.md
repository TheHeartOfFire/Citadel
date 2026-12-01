# Citadel Ecosystem — Suite-Wide Assistant & Engineering Rules

> Applies to **all** projects in the Citadel solution (`Citadel.Contracts`, `Citadel.Hub.*`, `samples/*`, and future spoke modules). Individual modules may add a local `AGENTS.md` for module-specific context.

## 1. Architecture & Layer Separation
Follow strict **Clean Architecture (Onion)** + **MVVM**:
- **`Citadel.Contracts`**: Zero external runtime dependencies. Pure C# DTOs, enums, and JSON serialization conventions (`CitadelJsonOptions`).
- **`Citadel.Hub.Core`**: Domain models (`NorthStarProfile`, `ModuleRegistration`), interfaces (`IModuleRegistry`, `IHubAggregator`, `IEventRouter`, `IIngestRouter`), and domain services. **No UI, EF Core, or HTTP client references.**
- **`Citadel.Hub.Infrastructure`**: EF Core SQLite repositories, resilient HTTP module clients, Serilog/OpenTelemetry plumbing, Nomad file watchers, DPAPI secret storage.
- **`Citadel.Hub.App` / UI**: **Avalonia UI** + `CommunityToolkit.Mvvm` (`ObservableObject`, `[RelayCommand]`, `[ObservableProperty]`) + `Microsoft.Extensions.DependencyInjection`. Keep Views thin; all UI logic lives in ViewModels.
- **`Citadel.Hub.Server`**: ASP.NET Core Web API + SignalR + OpenAPI.

## 2. Test-Driven Development (TDD)
- **Write failing tests first** (Red → Green → Refactor) using **xUnit** + **FluentAssertions** (and **Avalonia.Headless.XUnit** for UI/ViewModels).
- Never bypass or relax assertions to make a test pass.

## 3. Coding Standards
- **Target Framework:** `.NET 10` (`net10.0`) with nullable reference types (`<Nullable>enable</Nullable>`) and implicit usings enabled.
- **File-Scoped Namespaces:** `namespace Citadel.Contracts.Models;`
- **One Public Type Per File:** Do not combine unrelated classes/records in one file.
- **XML Documentation:** Required on all public types, properties, and methods (`GenerateDocumentationFile` is enabled).
- **Async/Await:** Always use `async`/`await` with `CancellationToken` for all I/O and HTTP calls.
- **Logging:** Use **Serilog** structured logging; never log sensitive journal, financial, biometric, or secret values.

## 4. Theming, Accessibility, & Localization
- **Theming:** All UI colors/radii/fonts must reference semantic theme tokens (`ThemeEngine`), never hardcoded hex values. Support **Heartfire Dark/Light**, **Standard Dark/Light**, **High Contrast**, **Color-Blind Safe** palettes, and per-module theme overrides.
- **Localization:** All user-facing strings must use `.resx` resources via `ILocalizationService`; pass `Accept-Language` to modules.

## 5. Git & Versioning
- Use **Conventional Commits** (`feat:`, `fix:`, `test:`, `docs:`, `ci:`, `refactor:`).
- Versioning is tag-driven via **MinVer** (`v0.1.0-alpha.1`, etc.).
