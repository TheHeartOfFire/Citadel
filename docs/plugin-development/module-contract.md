# Citadel Module Contract Specification

## Serialization Conventions
All JSON payloads use:
- **camelCase** property names (`launchUrl`, `startUtc`, `isCompleted`)
- **String enums** (`"Metrics"`, `"LocalOnly"`, `"High"`)
- **UTC ISO-8601 timestamps** (`2026-12-01T14:00:00Z`)
- Null properties omitted when writing

## Standard Headers
| Header | Direction | Purpose |
| :--- | :--- | :--- |
| `X-Citadel-Correlation-Id` | Hub → Module | Trace ID propagated across Hub and module logs. |
| `X-Citadel-Theme` | Hub → Module | Resolved theme ID (suite-wide or per-module override). |
| `Accept-Language` | Hub → Module | Active user locale (BCP 47, e.g. `en-US`, `es-ES`). |

## Local Discovery (Lone Wolf Mode)
When running locally on Windows, modules may write a discovery heartbeat file to:
`%AppData%/Citadel/discovery/<module-id>.json`
containing `{ "id": "<module-id>", "baseUrl": "http://localhost:<port>", "pid": 12345 }`.

## AI Trust & Privacy
Modules declare a `defaultAiTrustTier` (`Off`, `LocalOnly`, `RedactedCloud`, `FullCloud`) in their manifest. The Hub enforces the user's configured tier before routing any module data to `Citadel.AI`.
