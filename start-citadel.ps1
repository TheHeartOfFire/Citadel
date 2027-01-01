<#
.SYNOPSIS
    Launches the Citadel Hub and spoke modules together on dedicated ports.
.PARAMETER All
    Also launches all scaffolded spoke modules (Budget, Journaling, Biometrics, HoneyDo, Ai).
.PARAMETER IncludeServer
    Also launches Citadel.Hub.Server (REST + SignalR + Scalar OpenAPI).
#>
param(
    [switch]$All,
    [switch]$IncludeServer
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$spokes = @(
    @{ Name = "Planner";     Project = "src/modules/Citadel.Modules.Planner/Citadel.Modules.Planner.csproj";         Url = "http://localhost:55481" }
    @{ Name = "ProjectMgmt"; Project = "src/modules/Citadel.Modules.ProjectMgmt/Citadel.Modules.ProjectMgmt.csproj"; Url = "http://localhost:55483" }
)

if ($All) {
    $spokes += @(
        @{ Name = "Budget";     Project = "src/modules/Citadel.Modules.Budget/Citadel.Modules.Budget.csproj";         Url = "http://localhost:55485" }
        @{ Name = "Journaling"; Project = "src/modules/Citadel.Modules.Journaling/Citadel.Modules.Journaling.csproj"; Url = "http://localhost:55487" }
        @{ Name = "Biometrics"; Project = "src/modules/Citadel.Modules.Biometrics/Citadel.Modules.Biometrics.csproj"; Url = "http://localhost:55489" }
        @{ Name = "HoneyDo";    Project = "src/modules/Citadel.Modules.HoneyDo/Citadel.Modules.HoneyDo.csproj";       Url = "http://localhost:55491" }
        @{ Name = "Ai";         Project = "src/modules/Citadel.Modules.Ai/Citadel.Modules.Ai.csproj";                 Url = "http://localhost:55493" }
    )
}

if ($IncludeServer) {
    $spokes += @(
        @{ Name = "Hub.Server"; Project = "src/Citadel.Hub.Server/Citadel.Hub.Server.csproj"; Url = "http://localhost:55470" }
    )
}

Write-Host "Building Citadel solution..." -ForegroundColor Cyan
dotnet build "$root/Citadel.slnx" --nologo
if ($LASTEXITCODE -ne 0) {
    throw "Build failed."
}

$started = @()
try {
    foreach ($spoke in $spokes) {
        $projPath = Join-Path $root $spoke.Project
        Write-Host "Starting $($spoke.Name) at $($spoke.Url)..." -ForegroundColor Green
        $proc = Start-Process -FilePath "dotnet" `
            -ArgumentList "run --no-build --project `"$projPath`" --urls $($spoke.Url)" `
            -PassThru `
            -WindowStyle Minimized
        $started += $proc
    }

    # Give spokes a moment to bind ports and write discovery heartbeats
    Start-Sleep -Seconds 2

    Write-Host "Launching Citadel.Hub.App..." -ForegroundColor Cyan
    dotnet run --no-build --project "$root/src/Citadel.Hub.App/Citadel.Hub.App.csproj"
}
finally {
    Write-Host "Stopping background Citadel processes..." -ForegroundColor Yellow
    foreach ($proc in $started) {
        if ($proc -and -not $proc.HasExited) {
            Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        }
    }
}
