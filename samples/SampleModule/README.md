# SampleModule

A minimal, standalone reference module demonstrating how to implement `Citadel.Contracts` in .NET 10.

## Run Locally
```bash
dotnet run --project samples/SampleModule/SampleModule.csproj
```

Then inspect:
- `GET /citadel/manifest`
- `GET /citadel/health`
- `GET /citadel/tasks`
- `GET /citadel/metrics`
- `POST /citadel/ingest`
