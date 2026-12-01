# Citadel.Contracts — Module Rules

- **Zero External Dependencies:** `Citadel.Contracts` must never reference EF Core, ASP.NET Core, Avalonia, Serilog, or any third-party runtime packages. Only `System.*` BCL types are allowed.
- **Serialization:** All DTOs must round-trip cleanly through `CitadelJsonOptions.Default` (camelCase properties, string enums, UTC ISO-8601 dates).
- **XML Docs:** Every public record, class, enum, and property must have clear `<summary>` XML documentation for DocFX and 3rd-party plugin developers.
