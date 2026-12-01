# 3rd-Party Module Quickstart

Citadel modules are **independent, standalone-capable applications** that communicate with Citadel Hub over standard **HTTP/JSON** (so you can write a module in C#/.NET, Python, Node.js, Go, or Rust).

## 1. Minimum Required Endpoints
Every module must expose:
- `GET /citadel/manifest` → Returns a `ModuleManifest` declaring your module ID, name, version, `launchUrl`, and `capabilities`.
- `GET /citadel/health` → Returns a `ModuleHealthDto` (`Healthy`, `Degraded`, `Unhealthy`).

## 2. Optional Hub Projections
Implement whichever projections fit your module's domain:
- `GET /citadel/calendar?from={utc}&to={utc}` → `CalendarEventDto[]`
- `GET /citadel/tasks` & `POST /citadel/tasks/{id}/toggle` → `CompiledTaskDto[]`
- `GET /citadel/metrics` → `MetricCardDto[]`
- `POST /citadel/ingest` → Accepts `IngestItemDto` from the Hub's shared quick-capture bar.

## 3. Run the Reference Module
See [`samples/SampleModule`](../../samples/SampleModule/README.md) for a complete, minimal .NET 10 reference implementation using `Citadel.Contracts`:

```bash
dotnet run --project samples/SampleModule/SampleModule.csproj
```
