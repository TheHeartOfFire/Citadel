# Citadel

**Citadel** is a local-first, privacy-respecting, modular **LifeOS** ecosystem built on **.NET 10**, **Avalonia UI**, **Clean Architecture**, and **HTTP/JSON Module Contracts**.

Rather than a single monolith wearing every hat, Citadel separates concerns into:
- **Citadel Hub** — Command Center, Personal North Star, Consolidated Calendar, Compiled Task List, Telemetry Strip, Quick-Capture Router, and Event Bus.
- **Standalone-Capable Modules** — Independent apps (Personal Budgeting, Planner, Project Management, Journaling, Biometrics, and optional zero-trust `Citadel.AI`) that run standalone *or* slot into the Hub.

## 3-Tier Operation Modes
1. **Lone Wolf (Local-Only):** Local SQLite + localhost module auto-discovery (`%AppData%/Citadel/discovery/`).
2. **The Nomad (File Sync):** Cloud-folder watched JSON Bridge files (OneDrive / Dropbox).
3. **The Citadel (Server Sync):** Self-hosted `Citadel.Hub.Server` (Docker / Raspberry Pi 4 / Cloud) coordinating desktop, mobile, future web clients, and external bridges.

## Documentation
- [3rd-Party Module Quickstart](docs/plugin-development/quickstart.md)
- [Module Contract Specification](docs/plugin-development/module-contract.md)
- [Sample Reference Module](samples/SampleModule)

## License
MIT — see [LICENSE](LICENSE).
